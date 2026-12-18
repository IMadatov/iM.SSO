using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static iM.SSO.Api.Tests.EndUserTestData;

namespace iM.SSO.Api.Tests;

public sealed class EndUserSignOutTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string SignOutUrl = "/api/end-users/sign-out";
    private const string GenerateUrl = "/api/end-users/generate";
    private readonly AuthWebApplicationFactory _factory;

    public EndUserSignOutTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Sign_out_revokes_session_clears_cookie_and_blocks_generate()
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"so-ok-{Tag()}");
        var clientId = await SeedClientAsync(_factory);

        var response = await client.PostAsync(SignOutUrl, null);

        await AssertSuccessAsync(response);
        var setCookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            v => v.StartsWith(SessionCookie + "=", StringComparison.Ordinal));
        Assert.Contains("expires=Thu, 01 Jan 1970", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/end-users", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(Assert.Single(await SessionsForAsync(_factory, id)).RevokedAt);

        var generate = await client.PostAsJsonAsync(GenerateUrl, new { clientId, redirectUri = Callback });
        Assert.Equal(HttpStatusCode.Unauthorized, generate.StatusCode);
    }

    [Fact]
    public async Task Replayed_token_after_sign_out_cannot_generate()
    {
        var client = CreateHttpsClient(_factory);
        var userName = $"so-replay-{Tag()}";
        await RegisterAsync(client, userName, $"{userName}@example.com");
        var signIn = await client.PostAsJsonAsync("/api/end-users/sign-in", new { login = userName, password = "password1" });
        var token = SessionTokenFrom(signIn)!;
        var clientId = await SeedClientAsync(_factory);

        await AssertSuccessAsync(await client.PostAsync(SignOutUrl, null));

        using var request = new HttpRequestMessage(HttpMethod.Post, GenerateUrl)
        {
            Content = JsonContent.Create(new { clientId, redirectUri = Callback }),
        };
        request.Headers.Add("Cookie", $"{SessionCookie}={token}");
        var generate = await CreateHttpsClient(_factory).SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, generate.StatusCode);
    }

    [Fact]
    public async Task Sign_out_without_cookie_returns_200()
    {
        await AssertSuccessAsync(await CreateHttpsClient(_factory).PostAsync(SignOutUrl, null));
    }

    [Fact]
    public async Task Second_sign_out_keeps_first_revocation_time()
    {
        var client = CreateHttpsClient(_factory);
        var userName = $"so-twice-{Tag()}";
        var id = await RegisterAsync(client, userName, $"{userName}@example.com");
        var signIn = await client.PostAsJsonAsync("/api/end-users/sign-in", new { login = userName, password = "password1" });
        var token = SessionTokenFrom(signIn)!;

        await client.PostAsync(SignOutUrl, null);
        var first = Assert.Single(await SessionsForAsync(_factory, id)).RevokedAt;

        using var again = new HttpRequestMessage(HttpMethod.Post, SignOutUrl);
        again.Headers.Add("Cookie", $"{SessionCookie}={token}");
        await AssertSuccessAsync(await CreateHttpsClient(_factory).SendAsync(again));

        Assert.Equal(first, Assert.Single(await SessionsForAsync(_factory, id)).RevokedAt);
    }

    private static async Task AssertSuccessAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Single(doc.RootElement.EnumerateObject());
        Assert.True(doc.RootElement.GetProperty("success").GetBoolean());
    }
}
