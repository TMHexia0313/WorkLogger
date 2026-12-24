using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using WorkLogger.Models.Redmine;

namespace WorkLogger.Services;

/// <summary>
/// Redmine REST API クライアント (Phase 6)。
/// </summary>
/// <remarks>
/// <para>
/// HttpClient で Redmine に接続し、API キー認証でデータを取得。
/// Lychee Redmine (標準 REST API) を想定。
/// </para>
/// <para>
/// ページング対応: projects.json は 1 ページ 25 件 (デフォルト)。
/// offset を回して全件取得する。
/// </para>
/// </remarks>
public class RedmineClient : IRedmineClient
{
    private readonly HttpClient _httpClient;
    private readonly HttpClient _postClient;
    private bool _disposed;

    /// <summary>
    /// <see cref="RedmineClient"/> を初期化する。
    /// </summary>
    /// <remarks>POST は 307/308 による再送やログイン画面への転送を防ぐためリダイレクトを無効にする。</remarks>
    /// <param name="baseUrl">Redmine の URL (例: https://redmine.example.com/)。</param>
    /// <param name="apiKey">Redmine API アクセスキー。</param>
    public RedmineClient(string baseUrl, string apiKey)
        : this(baseUrl, apiKey, new HttpClientHandler { AllowAutoRedirect = false })
    {
    }

    public RedmineClient(string baseUrl, string apiKey, HttpMessageHandler postHandler)
    {
        _httpClient = CreateClient(baseUrl, apiKey, new HttpClientHandler());
        _postClient = CreateClient(baseUrl, apiKey, postHandler);
    }

    private static HttpClient CreateClient(string baseUrl, string apiKey, HttpMessageHandler handler)
    {
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri(baseUrl),
            Timeout = TimeSpan.FromSeconds(30)
        };
        // API キー認証 (ヘッダ方式)
        client.DefaultRequestHeaders.Add("X-Redmine-API-Key", apiKey);
        return client;
    }

    /// <summary>
    /// 接続テスト。プロジェクト一覧の 1 ページ目を取得できれば成功。
    /// </summary>
    /// <returns>成功なら (true, 総件数)、失敗なら (false, エラーメッセージ)。</returns>
    public async Task<(bool Success, string Message)> TestConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync(
                "projects.json?limit=1", cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return (false, $"HTTP {(int)response.StatusCode} {response.StatusCode}");
            }

            var result = await response.Content.ReadFromJsonAsync<RedmineProjectsResponse>(
                cancellationToken: cancellationToken);

            return (true, $"接続成功。プロジェクト総数: {result?.TotalCount ?? 0} 件");
        }
        catch (HttpRequestException ex)
        {
            return (false, $"接続エラー: {ex.Message}");
        }
        catch (TaskCanceledException)
        {
            return (false, "接続タイムアウト (30秒)");
        }
        catch (Exception ex)
        {
            return (false, $"予期しないエラー: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>
    /// 全プロジェクトを取得する (ページング対応、全件)。
    /// </summary>
    /// <returns>全プロジェクトのリスト。</returns>
    public async Task<IReadOnlyList<RedmineProject>> GetAllProjectsAsync(
        CancellationToken cancellationToken = default)
    {
        var allProjects = new List<RedmineProject>();
        int offset = 0;
        const int limit = 100;  // 1 ページ 100 件 (Redmine 最大)

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var response = await _httpClient.GetAsync(
                $"projects.json?offset={offset}&limit={limit}", cancellationToken);
            response.EnsureSuccessStatusCode();

            var page = await response.Content.ReadFromJsonAsync<RedmineProjectsResponse>(
                cancellationToken: cancellationToken);

            if (page is null || page.Projects.Count == 0)
            {
                break;
            }

            allProjects.AddRange(page.Projects);

            // 全件取得したら終了
            if (allProjects.Count >= page.TotalCount)
            {
                break;
            }

            offset += limit;
        }

        return allProjects;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _httpClient.Dispose();
        _postClient.Dispose();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

   

    /// <summary>
    /// Redmine の作業分類 (time_entry_activities) を取得する (Phase 7)。
    /// </summary>
    /// <returns>作業分類のリスト (id + name)。</returns>
    public async Task<IReadOnlyList<RedmineActivity>> GetTimeEntryActivitiesAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync(
            "enumerations/time_entry_activities.json", cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<RedmineActivitiesResponse>(
            cancellationToken: cancellationToken);

        return result?.Activities ?? new List<RedmineActivity>();
    }

    /// <summary>
    /// time_entry を Redmine に登録する (Phase 7、書き込み)。
    /// </summary>
    /// <param name="submission">送信対象 (日次×issue_id 合算済み)。</param>
    /// <returns>false は登録拒否が確定した場合のみ。結果不明は例外で通知する。</returns>
    public async Task<(bool Success, string Message)> PostTimeEntryAsync(
        TimeEntrySubmission submission,
        CancellationToken cancellationToken = default)
    {
        // issue_id を数値に変換
        if (!int.TryParse(submission.IssueId, out var issueId))
        {
            return (false, $"チケット番号が不正: {submission.IssueId}");
        }

        // JSON body 構築
        var body = new TimeEntryPostBody
        {
            TimeEntry = new TimeEntryData
            {
                IssueId = issueId,
                Hours = submission.Hours,
                ActivityId = submission.ActivityId,
                Comments = submission.Comments,
                SpentOn = submission.SpentOn.ToString("yyyy-MM-dd")
            }
        };

        // POST 送信
        using var response = await _postClient.PostAsJsonAsync(
            "time_entries.json", body, cancellationToken);

        var status = (int)response.StatusCode;
        if (status is 200 or 201 or 204)
            return (true, $"#{issueId} {submission.SpentOn:MM/dd} {submission.Hours}h 送信成功");

        // タイムアウトやプロキシの 5xx 等では登録済みの可能性がある。
        if (status is 400 or 401 or 403 or 404 or 405 or 415 or 422)
        {
            var message = $"#{issueId} 登録拒否: HTTP {status} {response.StatusCode}";
            var detail = await ReadRejectionAsync(response.Content, cancellationToken);
            return (false, detail.Length == 0 ? message : $"{message}\n{detail}");
        }

        throw new HttpRequestException($"登録結果不明: HTTP {status}", null, response.StatusCode);
    }

    private async Task<string> ReadRejectionAsync(HttpContent content, CancellationToken ct)
    {
        const int maxLength = 240;
        string detail;
        try
        {
            var body = (await content.ReadAsStringAsync(ct)).Trim();
            detail = ExtractErrorText(body);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or HttpRequestException)
        {
            // 拒否は確定済み。本文を解釈できない場合もステータスを返す。
            return "";
        }

        // JSON のエスケープを解いた後、切り詰める前に、送信したキーと認証情報を除く。
        foreach (var key in _postClient.DefaultRequestHeaders.GetValues("X-Redmine-API-Key"))
        {
            if (!string.IsNullOrWhiteSpace(key))
                detail = detail.Replace(key, "[非表示]", StringComparison.OrdinalIgnoreCase);
        }
        detail = Regex.Replace(detail,
            @"(?i)(?:x-redmine-api-key|api[ _-]?key|authorization|bearer |cookie|password|token|secret|パスワード|APIキー|[?&]key=|https?://[^\s/]*@).*",
            "[非表示]", RegexOptions.Singleline | RegexOptions.NonBacktracking);
        detail = Regex.Replace(detail, @"\s+", " ").Trim();
        if (detail.Length <= maxLength) return detail;
        var end = char.IsHighSurrogate(detail[maxLength - 1]) ? maxLength - 1 : maxLength;
        return detail[..end] + "…";
    }

    private static string ExtractErrorText(string body)
    {
        if (body.StartsWith('<'))
        {
            // プロキシ等の HTML 応答はフォームやスクリプトを表示せず、タイトルだけを使う。
            var title = Regex.Match(body, @"<title\b[^>]*>([^<]*)</title>",
                RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
            return System.Net.WebUtility.HtmlDecode(title.Groups[1].Value);
        }
        if (!body.StartsWith('{') && !body.StartsWith('[') && !body.StartsWith('"')) return body;

        // Redmine の errors 配列または単一のエラー文だけを取り出す。
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        var value = root;
        if (root.ValueKind == JsonValueKind.Object &&
            !root.TryGetProperty("errors", out value) &&
            !root.TryGetProperty("message", out value) &&
            !root.TryGetProperty("error", out value))
            return "";
        if (value.ValueKind == JsonValueKind.String) return value.GetString() ?? "";
        if (value.ValueKind != JsonValueKind.Array) return "";
        return string.Join(" / ", value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()));
    }

    /// <summary>
    /// プロジェクトの末端(リーフ)チケットを取得する (Phase 9)。
    /// tracker=4,5 を全取得 → 子を持たないものだけ抽出、親名付与。
    /// </summary>
    /// <param name="progress">取得件数の進捗通知 (UI 固まり防止)。</param>
    public async Task<IReadOnlyList<RedmineLeafIssue>> GetLeafIssuesAsync(
        string projectId,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        // 1. 全チケット取得 (tracker=4,5, parent 込み)
        var all = new List<RedmineIssue>();
        foreach (var trackerId in new[] { 4, 5 })
        {
            int offset = 0;
            const int limit = 100;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var url = $"issues.json?project_id={projectId}" +
                          $"&tracker_id={trackerId}&status_id=open" +
                          $"&offset={offset}&limit={limit}";
                var res = await _httpClient.GetAsync(url, cancellationToken);
                res.EnsureSuccessStatusCode();
                var page = await res.Content.ReadFromJsonAsync<RedmineIssuesResponse>(
                    cancellationToken: cancellationToken);
                if (page is null || page.Issues.Count == 0) break;
                all.AddRange(page.Issues);
                progress?.Report(all.Count);  // 進捗通知
                if (page.Issues.Count < limit) break;
                offset += limit;
            }
        }

        // 2. 親 ID 集合 (誰かの親になっている id)
        var parentIds = all
            .Where(i => i.Parent is not null)
            .Select(i => i.Parent!.Id)
            .ToHashSet();

        // 3. id → subject 辞書 (親名解決用)
        var subjectById = all.ToDictionary(i => i.Id, i => i.Subject);

        // 4. リーフ抽出 (子を持たない) + 親名付与
        var leaves = all
            .Where(i => !parentIds.Contains(i.Id))  // 子を持たない = リーフ
            .Select(i =>
            {
                string? parentName = null;
                if (i.Parent is not null)
                {
                    // 親名を辞書から引く。集合外なら "#親ID" (Q2)
                    parentName = subjectById.TryGetValue(i.Parent.Id, out var pn)
                        ? pn
                        : $"#{i.Parent.Id}";
                }
                return new RedmineLeafIssue(i.Id, i.Subject, parentName);
            })
            .ToList();

        return leaves;
    }

    /// <summary>
    /// プロジェクトの全チケットを階層ノードとして取得する (Phase 9)。
    /// tracker=4,5, status=open を全件取得し、親子関係(ParentId)を保持。
    /// リーフ判定はせず、UI 側でドリルダウンする。
    /// </summary>
    /// <param name="progress">取得件数の進捗通知。</param>
    public async Task<IReadOnlyList<TicketNode>> GetTicketNodesAsync(
        string projectId,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var all = new List<RedmineIssue>();

        foreach (var trackerId in new[] { 4, 5 })
        {
            int offset = 0;
            const int limit = 100;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var url = $"issues.json?project_id={projectId}" +
                          $"&tracker_id={trackerId}&status_id=open" +
                          $"&offset={offset}&limit={limit}";
                var res = await _httpClient.GetAsync(url, cancellationToken);
                res.EnsureSuccessStatusCode();
                var page = await res.Content.ReadFromJsonAsync<RedmineIssuesResponse>(
                    cancellationToken: cancellationToken);
                if (page is null || page.Issues.Count == 0) break;
                all.AddRange(page.Issues);
                progress?.Report(all.Count);
                if (page.Issues.Count < limit) break;
                offset += limit;
            }
        }

        // RedmineIssue → TicketNode (親子関係を保持)
        return all
            .Select(i => new TicketNode(
                Id: i.Id,
                Subject: i.Subject,
                ParentId: i.Parent?.Id))
            .ToList();
    }
}