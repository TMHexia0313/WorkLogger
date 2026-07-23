using WorkLogger.Services;
using WorkLogger.Tests.Fakes;
using Xunit;
using static WorkLogger.Services.ConfigMigrationPlanner;

namespace WorkLogger.Tests;

public class ConfigMigrationPlannerTests
{
    // --- DecideSource: 読み込み先の3分岐 ---

    [Fact]
    public void DecideSource_新位置にあれば新位置を使う()
    {
        Assert.Equal(ConfigSource.UseNew, DecideSource(newExists: true, oldExists: false));
    }

    [Fact]
    public void DecideSource_新位置優先_両方あっても新位置を使う()
    {
        // 移行済みで旧が残っている状態 (Copy昇格・旧残す) でも新を読む
        Assert.Equal(ConfigSource.UseNew, DecideSource(newExists: true, oldExists: true));
    }

    [Fact]
    public void DecideSource_旧位置のみなら移行する()
    {
        Assert.Equal(ConfigSource.MigrateFromOld, DecideSource(newExists: false, oldExists: true));
    }

    [Fact]
    public void DecideSource_どちらも無ければデフォルト生成()
    {
        Assert.Equal(ConfigSource.CreateDefault, DecideSource(newExists: false, oldExists: false));
    }

    // --- DecideSchemaAction: スキーマ比較の境界 ---

    [Fact]
    public void DecideSchemaAction_同一ならそのまま()
    {
        Assert.Equal(SchemaAction.UpToDate, DecideSchemaAction(configSchema: 1, currentSchema: 1));
    }

    [Fact]
    public void DecideSchemaAction_フィールド欠如_ゼロは移行対象()
    {
        // 旧 config は SchemaVersion フィールドが無く 0 になる → Migrate
        Assert.Equal(SchemaAction.Migrate, DecideSchemaAction(configSchema: 0, currentSchema: 1));
    }

    [Fact]
    public void DecideSchemaAction_configが古ければ移行()
    {
        Assert.Equal(SchemaAction.Migrate, DecideSchemaAction(configSchema: 1, currentSchema: 3));
    }

    [Fact]
    public void DecideSchemaAction_configが新しければダウングレード検出()
    {
        Assert.Equal(SchemaAction.Downgrade, DecideSchemaAction(configSchema: 2, currentSchema: 1));
    }
    [Fact]
    public void 旧config_SchemaVersion欠如は0にデシリアライズされる()
    {
        // v1.3.x 時点の config.json (SchemaVersion フィールド無し) を模す
        var json = """
        {"dataDirectory":"./data","logsDirectory":"./data/logs",
         "businessDayCutoffHour":5,"warnOnBusinessDayCrossover":true,
         "recentEntriesDisplayCount":20}
        """;
        var opts = new System.Text.Json.JsonSerializerOptions
        { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase };

        var config = System.Text.Json.JsonSerializer.Deserialize<WorkLogger.Models.AppConfig>(json, opts);

        Assert.NotNull(config);
        Assert.Equal(0, config!.SchemaVersion);
        // 欠如=0 なので Migrate 判定になることの確認
        Assert.Equal(ConfigMigrationPlanner.SchemaAction.Migrate,
            ConfigMigrationPlanner.DecideSchemaAction(config.SchemaVersion, WorkLogger.Models.AppConfig.CurrentSchema));
    }

    [Fact]
    public void DecideSchemaAction_V1ToV2_ReturnsMigrate()
    {
        var action = ConfigMigrationPlanner.DecideSchemaAction(1, 2);   // 引数名は実シグネチャに合わせて
        Assert.Equal(ConfigMigrationPlanner.SchemaAction.Migrate, action);
    }

    [Fact]
    public async Task MigrateToKeyOnly_旧URLを返し2回目はnull_冪等()
    {
        var store = new FakeCredentialStore(new("key")) { MigrateStubUrl = "https://old/" };
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal("https://old/", await store.MigrateToKeyOnlyAsync(ct));  // 1回目：吸出
        Assert.Null(await store.MigrateToKeyOnlyAsync(ct));                    // 2回目：移行不要
    }

}