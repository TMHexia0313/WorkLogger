using WorkLogger.Models;
using WorkLogger.Services;
using WorkLogger.Tests.Fakes;
using WorkLogger.ViewModels;
using Xunit;

namespace WorkLogger.Tests.ViewModels;

public class SettingsViewModelTests
{
    private static SettingsViewModel Build(
        FakeCredentialStore store, FakeRedmineClient client)
    {
        var config = AppConfig.CreateDefault();
        return new SettingsViewModel(
            config,
            new AppConfigLoader(),          // 使わないメソッドは呼ばれない
            new LogsMigrationService(),
            store,
            new FakeRedmineClientFactory(client));
    }

    [Fact]
    public async Task LoadRedmineCredential_未保存_デフォルトURLが入る()
    {
        var vm = Build(new FakeCredentialStore(cred: null), new FakeRedmineClient());
        await vm.LoadRedmineCredentialAsync();
        Assert.Equal("https://redmine.example.com/", vm.RedmineBaseUrl);
        Assert.Equal("", vm.RedmineApiKey);
    }

    [Fact]
    public async Task LoadRedmineCredential_保存済み_その値が入る()
    {
        var vm = Build(new FakeCredentialStore(new("https://saved/", "k123")), new FakeRedmineClient());
        await vm.LoadRedmineCredentialAsync();
        Assert.Equal("https://saved/", vm.RedmineBaseUrl);
        Assert.Equal("k123", vm.RedmineApiKey);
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