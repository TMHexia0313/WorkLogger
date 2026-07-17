using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using WorkLogger.Models;

namespace WorkLogger.Services;

/// <summary>
/// JSON ファイルによるプロジェクトマスタリポジトリ実装。
/// </summary>
/// <remarks>
/// <para>
/// Phase 1 では <c>{dataDirectory}/projects.json</c> から読み込む。
/// ファイル未存在時はデフォルトマスタを自動生成する。
/// </para>
/// </remarks>
public class ProjectRepository : IProjectRepository
{
    private readonly string _newPath; // conf/projects.json (新・正)
    private readonly string _oldPath; // {legacyDataDir}/projects.json (旧・移行元)
    /// <summary>JSON シリアライザ設定。</summary>
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// <see cref="ProjectRepository"/> の新しいインスタンスを初期化する。
    /// </summary>
    /// <param name="dataDirectory">データディレクトリのパス。省略時は <c>./data</c>。</param>
    /// <param name="confDirectory">設定フォルダ (exe直下/conf)。新位置の基準。</param>
    /// <param name="legacyDataDirectory">旧 projects.json のあった data フォルダ (移行元)。</param>
    public ProjectRepository(string confDirectory, string? legacyDataDirectory = null)
    {
        _newPath = Path.Combine(confDirectory, "projects.json");
        _oldPath = Path.Combine(legacyDataDirectory ?? "./data", "projects.json");

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
    }


    /// <inheritdoc/>
    public async Task<IReadOnlyList<ProjectMaster>> LoadAllAsync(
        CancellationToken cancellationToken = default)
    {
        var source = ConfigMigrationPlanner.DecideSource(
            newExists: File.Exists(_newPath),
            oldExists: File.Exists(_oldPath));

        // 旧位置のみ → 新位置(conf/)へ Copy 昇格 (旧は残す)。以降は新位置を読む。
        if (source == ConfigMigrationPlanner.ConfigSource.MigrateFromOld)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_newPath)!);
            File.Copy(_oldPath, _newPath, overwrite: false);
            Serilog.Log.Information(
                "旧 projects.json ({Old}) を新位置 ({New}) へ移行しました。旧ファイルは残置します。",
                _oldPath, _newPath);
        }
        // どちらも無ければデフォルト生成 (新位置に書く)
        else if (source == ConfigMigrationPlanner.ConfigSource.CreateDefault)
        {
            var defaults = CreateDefaultProjects();
            await SaveAsync(defaults, cancellationToken);
            return defaults;
        }

        string json = await File.ReadAllTextAsync(_newPath, cancellationToken);
        var wrapper = JsonSerializer.Deserialize<ProjectsFileWrapper>(json, _jsonOptions);
        if (wrapper is null || wrapper.Projects is null)
            throw new JsonException($"プロジェクトマスタファイルの内容が不正です: {_newPath}");

        return wrapper.Projects;
    }

    /// <summary>
    /// プロジェクトマスタリストをファイルに書き込む（内部利用）。
    /// </summary>
    public async Task SaveAsync(
        IReadOnlyList<ProjectMaster> projects,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_newPath)!);

        var wrapper = new ProjectsFileWrapper(Version: 1, Projects: projects);
        string json = JsonSerializer.Serialize(wrapper, _jsonOptions);

        await File.WriteAllTextAsync(
            _newPath,
            json,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken);
    }

    /// <summary>
    /// デフォルトのプロジェクトマスタを生成する（初回起動時のフォールバック）。
    /// </summary>
    private static IReadOnlyList<ProjectMaster> CreateDefaultProjects() =>
        new List<ProjectMaster>
        {
            new(
                Id: "internal",
                DisplayName: "社内業務",
                RedmineProjectId: null,
                Activities: new[]
                {
                    new Activity("メール対応", null),
                    new Activity("資料作成", null),
                    new Activity("後進育成", null),
                    new Activity("研修", null),
                    new Activity("その他", null)
}
            ),
            new(
                Id: "sample-project",
                DisplayName: "サンプル案件（削除して構いません）",
                RedmineProjectId: null,
                Activities: new[]
                {
                    new Activity("要件定義", null),
                    new Activity("設計", null),
                    new Activity("開発", null),
                    new Activity("検証", null),
                    new Activity("会議", null)
                }
            )
        };

    /// <summary>
    /// projects.json ファイルの外側構造を表す内部型。
    /// </summary>
    /// <remarks>
    /// バージョン管理のため <c>version</c> フィールドを持つ。
    /// 将来のスキーマ変更時に読み分けできるように設計 (ADR-0016)。
    /// </remarks>
    private record ProjectsFileWrapper(
        int Version,
        IReadOnlyList<ProjectMaster> Projects
    );
}