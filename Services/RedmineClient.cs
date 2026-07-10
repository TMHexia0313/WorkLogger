using System.Net.Http;
using System.Net.Http.Json;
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
public class RedmineClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private bool _disposed;

    /// <summary>
    /// <see cref="RedmineClient"/> を初期化する。
    /// </summary>
    /// <param name="baseUrl">Redmine の URL (例: https://xxx.example.com/)。</param>
    /// <param name="apiKey">Redmine API アクセスキー。</param>
    public RedmineClient(string baseUrl, string apiKey)
    {
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(baseUrl),
            Timeout = TimeSpan.FromSeconds(30)
        };
        // API キー認証 (ヘッダ方式)
        _httpClient.DefaultRequestHeaders.Add("X-Redmine-API-Key", apiKey);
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
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    public async Task<IReadOnlyList<RedmineIssue>> GetIssuesAsync(
        string projectId,
        CancellationToken cancellationToken = default)
    {
        var allIssues = new List<RedmineIssue>();

        // tracker_id=4 (タスク) と 5 (作業) を別々に取得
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

                var response = await _httpClient.GetAsync(url, cancellationToken);
                response.EnsureSuccessStatusCode();

                var page = await response.Content.ReadFromJsonAsync<RedmineIssuesResponse>(
                    cancellationToken: cancellationToken);

                if (page is null || page.Issues.Count == 0)
                {
                    break;
                }

                allIssues.AddRange(page.Issues);

                // このページが limit 未満 = 最終ページ
                if (page.Issues.Count < limit)
                {
                    break;
                }

                offset += limit;
            }
        }

        return allIssues;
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
    /// <returns>成功なら (true, メッセージ)、失敗なら (false, エラー詳細)。</returns>
    public async Task<(bool Success, string Message)> PostTimeEntryAsync(
        TimeEntrySubmission submission,
        CancellationToken cancellationToken = default)
    {
        try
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
            var response = await _httpClient.PostAsJsonAsync(
                "time_entries.json", body, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                return (true, $"#{issueId} {submission.SpentOn:MM/dd} {submission.Hours}h 送信成功");
            }

            // エラー詳細を取得
            var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
            return (false,
                $"#{issueId} 送信失敗: HTTP {(int)response.StatusCode} {response.StatusCode}\n{errorContent}");
        }
        catch (HttpRequestException ex)
        {
            return (false, $"#{submission.IssueId} 接続エラー: {ex.Message}");
        }
        catch (TaskCanceledException)
        {
            return (false, $"#{submission.IssueId} タイムアウト");
        }
        catch (Exception ex)
        {
            return (false, $"#{submission.IssueId} 予期しないエラー: {ex.GetType().Name}: {ex.Message}");
        }
    }
}