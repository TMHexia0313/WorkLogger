using WorkLogger.Models;
using WorkLogger.Services;
using WorkLogger.Tests.Fakes;
using WorkLogger.ViewModels;
using Xunit;

namespace WorkLogger.Tests.ViewModels;

public class SettingsViewModelTests
{
    private static SettingsViewModel Build(
    FakeCredentialStore store, FakeRedmineClient client, AppConfig? config = null)
    {
        config ??= AppConfig.CreateDefault();
        return new SettingsViewModel(
            config,
            new AppConfigLoader(),
            new LogsMigrationService(),
            store,
            new FakeRedmineClientFactory(client));
    }

    [Fact]
    public async Task LoadRedmineCredential_未設定_デフォルトURLが入る()
    {
        var vm = Build(new FakeCredentialStore(cred: null), new FakeRedmineClient());
        await vm.LoadRedmineCredentialAsync();
        Assert.Equal("https://redmine.example.com/", vm.RedmineBaseUrl);
        Assert.Equal("", vm.RedmineApiKey);
    }

    [Fact]
    public async Task LoadRedmineCredential_保存済み_URLはconfig_キーはstoreから入る()
    {
        // ADR-0042: URL は config、APIキーは dat(store)
        var config = AppConfig.CreateDefault() with { RedmineUrl = "https://saved/" };
        var vm = Build(new FakeCredentialStore(new("k123")), new FakeRedmineClient(), config);

        await vm.LoadRedmineCredentialAsync();

        Assert.Equal("https://saved/", vm.RedmineBaseUrl);   // config 由来
        Assert.Equal("k123", vm.RedmineApiKey);              // store 由来 (キーのみ)
    }

    [Fact]
    public async Task TestConnection_結果メッセージがそのまま反映される()
    {
        var client = new FakeRedmineClient { TestConnectionResult = (true, "接続成功。プロジェクト総数: 42 件") };
        var vm = Build(new FakeCredentialStore(cred: null), client);
        vm.RedmineBaseUrl = "https://x/";
        vm.RedmineApiKey = "key";

        await vm.TestRedmineConnectionCommand.ExecuteAsync(null);

        Assert.Equal("接続成功。プロジェクト総数: 42 件", vm.RedmineTestResult);
    }
}