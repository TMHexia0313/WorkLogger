using System.Net;
using System.Net.Http;
using System.Text;
using WorkLogger.Models.Redmine;
using WorkLogger.Services;
using Xunit;

namespace WorkLogger.Tests;

public class RedmineClientTests
{
    private const string DummyKey = "dummy-key-for-tests";
    private static readonly TimeEntrySubmission Entry = new(
        "123", new DateOnly(2026, 7, 17), 1, "設計", 15, [Guid.NewGuid()], "開発", "プロジェクト");

    private sealed class FakePostHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(DummyKey, Assert.Single(request.Headers.GetValues("X-Redmine-API-Key")));
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8)
            });
        }
    }

    private static RedmineClient CreateClient(HttpStatusCode status, string body) =>
        new("https://example.invalid/", DummyKey, new FakePostHandler(status, body));

    [Fact]
    public async Task 登録拒否でHTTPステータスとRedmineの理由を表示する()
    {
        using var client = CreateClient(HttpStatusCode.UnprocessableEntity,
            """{"errors":["時間を入力してください","作業分類が無効です"],"debug":"内部情報"}""");
        var result = await client.PostTimeEntryAsync(Entry, TestContext.Current.CancellationToken);
        Assert.False(result.Success);
        Assert.Contains("HTTP 422", result.Message);
        Assert.Contains("時間を入力してください", result.Message);
        Assert.Contains("作業分類が無効です", result.Message);
        Assert.DoesNotContain("内部情報", result.Message);
    }

    [Fact]
    public async Task JSONのエスケープを解除してAPIキーと認証情報を除外する()
    {
        using var client = CreateClient(HttpStatusCode.Forbidden,
            """{"errors":["権限不足 dummy\u002dkey-for-tests","Authorization: Bearer private-token"],"api_key":"other-key"}""");
        var result = await client.PostTimeEntryAsync(Entry, TestContext.Current.CancellationToken);
        Assert.False(result.Success);
        Assert.Contains("権限不足", result.Message);
        Assert.DoesNotContain(DummyKey, result.Message);
        Assert.DoesNotContain("private-token", result.Message);
        Assert.DoesNotContain("other-key", result.Message);
    }

    [Fact]
    public async Task プレーンテキストの拒否理由はキーを除去してから省略する()
    {
        using var client = CreateClient(HttpStatusCode.BadRequest,
            "日付が不正 " + new string('a', 224) + DummyKey + new string('b', 500));
        var result = await client.PostTimeEntryAsync(Entry, TestContext.Current.CancellationToken);
        Assert.False(result.Success);
        Assert.Contains("日付が不正", result.Message);
        Assert.DoesNotContain("dummy-key", result.Message);
        Assert.EndsWith("…", result.Message);
        Assert.True(result.Message.Length < 300);
    }

    [Fact]
    public async Task HTMLの拒否応答はタイトルだけ表示し認証情報を除く()
    {
        using var client = CreateClient(HttpStatusCode.Unauthorized,
            "<html><title>認証が必要 dummy&#45;key-for-tests</title><body>private-data</body></html>");
        var result = await client.PostTimeEntryAsync(Entry, TestContext.Current.CancellationToken);
        Assert.False(result.Success);
        Assert.Contains("HTTP 401", result.Message);
        Assert.Contains("認証が必要", result.Message);
        Assert.DoesNotContain(DummyKey, result.Message);
        Assert.DoesNotContain("private-data", result.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.TemporaryRedirect)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    public async Task 結果不明は本文を表示せず例外で通知する(HttpStatusCode status)
    {
        using var client = CreateClient(status, "応答本文 " + DummyKey);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.PostTimeEntryAsync(Entry, TestContext.Current.CancellationToken));
        Assert.Equal(status, error.StatusCode);
        Assert.DoesNotContain("応答本文", error.Message);
        Assert.DoesNotContain(DummyKey, error.Message);
    }
}
