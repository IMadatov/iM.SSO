using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static iM.SSO.Api.Tests.EndUserTestData;

namespace iM.SSO.Api.Tests;

public sealed class EndUserMeTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string MeUrl = "/api/end-users/me";
    private readonly AuthWebApplicationFactory _factory;

    public EndUserMeTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Me_with_session_returns_only_profile_fields()
    {
        var client = CreateHttpsClient(_factory);
        var userName = $"me-ok-{Tag()}";
        var id = await RegisterAndSignInAsync(client, userName);

        var response = await client.GetAsync(MeUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(
            ["displayName", "email", "id", "userName"],
            root.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(id, root.GetProperty("id").GetGuid());
        Assert.Equal(userName, root.GetProperty("userName").GetString());
        Assert.Equal($"{userName}@example.com", root.GetProperty("email").GetString());
        Assert.Equal("Sign In User", root.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Me_without_cookie_returns_401()
    {
        await AssertNotSignedInAsync(await CreateHttpsClient(_factory).GetAsync(MeUrl));
    }

    [Fact]
    public async Task Me_with_unknown_token_returns_401()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, MeUrl);
        request.Headers.Add("Cookie", $"{SessionCookie}=not-a-real-token");

        await AssertNotSignedInAsync(await CreateHttpsClient(_factory).SendAsync(request));
    }

    [Fact]
    public async Task Me_after_sign_out_returns_401()
    {
        var client = CreateHttpsClient(_factory);
        var userName = $"me-out-{Tag()}";
        await RegisterAsync(client, userName, $"{userName}@example.com");
        var signIn = await client.PostAsJsonAsync("/api/end-users/sign-in", new { login = userName, password = "password1" });
        var token = SessionTokenFrom(signIn)!;

        await client.PostAsync("/api/end-users/sign-out", null);

        using var request = new HttpRequestMessage(HttpMethod.Get, MeUrl);
        request.Headers.Add("Cookie", $"{SessionCookie}={token}");
        await AssertNotSignedInAsync(await CreateHttpsClient(_factory).SendAsync(request));
    }

    [Fact]
    public async Task Me_with_expired_session_returns_401()
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"me-exp-{Tag()}");
        await UpdateSessionsAsync(_factory, id, s => s.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1));

        await AssertNotSignedInAsync(await client.GetAsync(MeUrl));
    }

    [Fact]
    public async Task Me_for_deactivated_user_returns_401()
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"me-off-{Tag()}");
        await SetActiveAsync(_factory, id, isActive: false);

        await AssertNotSignedInAsync(await client.GetAsync(MeUrl));
    }

    private static async Task AssertNotSignedInAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Single(doc.RootElement.EnumerateObject());
        Assert.Equal("Not signed in.", doc.RootElement.GetProperty("error").GetString());
    }
}
