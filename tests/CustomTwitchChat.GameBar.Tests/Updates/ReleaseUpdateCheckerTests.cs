using System.Net;
using System.Text;
using CustomTwitchChat.GameBar.Core.Updates;
using Xunit;

namespace CustomTwitchChat.GameBar.Tests.Updates;

public sealed class ReleaseUpdateCheckerTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    [Fact]
    public async Task CheckForUpdateAsync_ReturnsUpdateAndPrefersAppInstallerAsset()
    {
        const string json = """
        {
          "tag_name": "v0.2.0",
          "html_url": "https://github.com/LevyArsOS/custom-twitch-chat-gamebar/releases/tag/v0.2.0",
          "assets": [
            { "name": "CustomTwitchChat.GameBar-v0.2.0-x64.zip", "browser_download_url": "https://example.com/app.zip" },
            { "name": "CustomTwitchChat.GameBar.appinstaller", "browser_download_url": "https://example.com/app.appinstaller" }
          ]
        }
        """;
        using var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
        var checker = new ReleaseUpdateChecker(handler);

        var result = await checker.CheckForUpdateAsync("0.1.1");

        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("0.1.1", result.CurrentVersion);
        Assert.Equal("0.2.0", result.LatestVersion);
        Assert.Equal("https://example.com/app.appinstaller", result.InstallerUrl);
    }

    [Fact]
    public async Task CheckForUpdateAsync_FallsBackToZipOrReleaseUrlAndHandlesEqualOrOlder()
    {
        const string zipOnlyJson = """
        {
          "tag_name": "v0.2.0",
          "html_url": "https://example.com/release",
          "assets": [
            { "name": "CustomTwitchChat.GameBar-v0.2.0-x64.zip", "browser_download_url": "https://example.com/app.zip" }
          ]
        }
        """;
        using var zipHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(zipOnlyJson, Encoding.UTF8, "application/json"),
        });
        var zipResult = await new ReleaseUpdateChecker(zipHandler).CheckForUpdateAsync("v0.1.1");
        Assert.True(zipResult.IsUpdateAvailable);
        Assert.Equal("https://example.com/app.zip", zipResult.InstallerUrl);

        var equalResult = await new ReleaseUpdateChecker(zipHandler).CheckForUpdateAsync("0.2.0");
        Assert.False(equalResult.IsUpdateAvailable);

        var olderResult = await new ReleaseUpdateChecker(zipHandler).CheckForUpdateAsync("0.3.0");
        Assert.False(olderResult.IsUpdateAvailable);

        var preReleaseUpgrade = await new ReleaseUpdateChecker(zipHandler).CheckForUpdateAsync("0.2.0-rc.1+build.4");
        Assert.True(preReleaseUpgrade.IsUpdateAvailable);
    }

    [Fact]
    public async Task CheckForUpdateAsync_SurvivesHttpErrorsMalformedJsonAndExceptions()
    {
        using var forbiddenHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        Assert.False((await new ReleaseUpdateChecker(forbiddenHandler).CheckForUpdateAsync("0.1.1")).IsUpdateAvailable);

        using var badJsonHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{not-json", Encoding.UTF8, "application/json"),
        });
        Assert.False((await new ReleaseUpdateChecker(badJsonHandler).CheckForUpdateAsync("0.1.1")).IsUpdateAvailable);

        using var arrayHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("[]", Encoding.UTF8, "application/json"),
        });
        Assert.False((await new ReleaseUpdateChecker(arrayHandler).CheckForUpdateAsync("0.1.1")).IsUpdateAvailable);

        using var throwingHandler = new StubHandler(_ => throw new HttpRequestException("offline"));
        Assert.False((await new ReleaseUpdateChecker(throwingHandler, "").CheckForUpdateAsync("")).IsUpdateAvailable);

        using var noTagHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });
        Assert.False((await new ReleaseUpdateChecker(noTagHandler).CheckForUpdateAsync("0.1.0")).IsUpdateAvailable);

        const string noAssetsJson = """
        {
          "tag_name": "v0.2.0",
          "html_url": "https://example.com/release",
          "assets": [
            { "name": "notes.txt", "browser_download_url": "" },
            { "name": "notes2.txt", "browser_download_url": "https://example.com/notes.txt" }
          ]
        }
        """;
        using var noAssetsHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(noAssetsJson, Encoding.UTF8, "application/json"),
        });
        var fallbackRes = await new ReleaseUpdateChecker(noAssetsHandler).CheckForUpdateAsync("0.1.0");
        Assert.True(fallbackRes.IsUpdateAvailable);
        Assert.Equal("https://example.com/release", fallbackRes.InstallerUrl);

        using var missingAssetsHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"tag_name\":\"v0.2.0\"}", Encoding.UTF8, "application/json"),
        });
        Assert.Equal(string.Empty, (await new ReleaseUpdateChecker(missingAssetsHandler).CheckForUpdateAsync("0.1.0")).InstallerUrl);

        Assert.False(ReleaseUpdateChecker.IsNewerVersion("bad", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("0.2.0", "bad"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("1", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("1.2.3.4.5", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("a.2.3", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("1.b.3", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("1.2.c", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("-1.0.0", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("1.-1.0", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("1.0.-1", "0.1.0"));
        Assert.True(ReleaseUpdateChecker.IsNewerVersion("0.2", "0.1.0"));
        Assert.False(ReleaseUpdateChecker.IsNewerVersion("0.2.0-rc.1", "0.2.0"));
    }
}
