namespace WorkLogger.Services;

/// <summary>
/// config.json の読み込み先決定とスキーマ移行判定を担う純粋関数群 (ADR-0041)。
/// 実 I/O は持たず、判断のみを行う (テスト対象)。
/// </summary>
public static class ConfigMigrationPlanner
{
    /// <summary>config.json をどこから読むかの判断結果。</summary>
    public enum ConfigSource
    {
        UseNew,         // 新位置 (data/) にある → そのまま読む
        MigrateFromOld, // 旧位置 (exe直下) のみ → Copy昇格して読む
        CreateDefault   // どちらも無い → デフォルト生成 (初回起動)
    }

    /// <summary>スキーマ番号の比較結果。</summary>
    public enum SchemaAction
    {
        UpToDate,   // config == current → そのまま
        Migrate,    // config <  current → マイグレーション適用
        Downgrade   // config >  current → 新版で作られた config (警告)
    }

    /// <summary>
    /// 新位置・旧位置の存在有無から読み込み先を決める。
    /// 新位置を最優先 (移行済みは触らない)。
    /// </summary>
    public static ConfigSource DecideSource(bool newExists, bool oldExists)
        => newExists ? ConfigSource.UseNew
         : oldExists ? ConfigSource.MigrateFromOld
         : ConfigSource.CreateDefault;

    /// <summary>
    /// config のスキーマ番号と現行スキーマ番号を比較して取るべき動作を返す。
    /// フィールド欠如の config はデシリアライズで 0 になり、Migrate と判定される。
    /// </summary>
    public static SchemaAction DecideSchemaAction(int configSchema, int currentSchema)
        => configSchema == currentSchema ? SchemaAction.UpToDate
         : configSchema < currentSchema ? SchemaAction.Migrate
         : SchemaAction.Downgrade;
}