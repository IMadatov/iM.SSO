using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using static iM.SSO.Api.Tests.EndUserTestData;

namespace iM.SSO.Api.Tests;

public sealed class EndUserGenerateTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string GenerateUrl = "/api/end-users/generate";
    private readonly AuthWebApplicationFactory _factory;

    public EndUserGenerateTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Generate_with_session_returns_only_redirect_url_and_stores_hashed_code()
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"gen-ok-{Tag()}");
        var clientId = await SeedClientAsync(_factory);
        var logsBefore = (await LogsForAsync(_factory, id)).Count;

        var response = await client.PostAsJsonAsync(GenerateUrl, new
        {
            clientId = $"  {clientId}  ",
            redirectUri = $"  {Callback}  ",
            state = "xyz 123",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Single(doc.RootElement.EnumerateObject());

        var redirectUrl = doc.RootElement.GetProperty("redirectUrl").GetString()!;
        Assert.StartsWith(Callback + "?", redirectUrl);
        var query = QueryHelpers.ParseQuery(new Uri(redirectUrl).Query);
        Assert.Equal(new[] { "code", "state" }, query.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal("xyz 123", query["state"].ToString());
        var code = query["code"].ToString();
        Assert.Equal(43, code.Length);

        var row = Assert.Single(await CodesForAsync(_factory, id));
        Assert.Equal(TokenHasher.Hash(code), row.CodeHash);
        Assert.Equal(clientId, row.ClientId);
        Assert.Equal(Callback, row.RedirectUri);
        Assert.Null(row.ConsumedAt);
        Assert.Equal(TimeSpan.FromMinutes(5), row.ExpiresAt - row.CreatedAt);

        Assert.Equal(logsBefore, (await LogsForAsync(_factory, id)).Count);
    }

    [Fact]
    public async Task One_session_generates_codes_for_two_clients_without_signing_in_again()
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"gen-sso-{Tag()}");
        var first = await SeedClientAsync(_factory);
        var second = await SeedClientAsync(_factory);

        var a = await client.PostAsJsonAsync(GenerateUrl, new { clientId = first, redirectUri = Callback });
        var b = await client.PostAsJsonAsync(GenerateUrl, new { clientId = second, redirectUri = Callback });

        Assert.Equal(HttpStatusCode.OK, a.StatusCode);
        Assert.Equal(HttpStatusCode.OK, b.StatusCode);
        var codes = await CodesForAsync(_factory, id);
        Assert.Equal(new[] { first, second }.Order(), codes.Select(c => c.ClientId).Order());
        Assert.Single(await SessionsForAsync(_factory, id));
    }

    [Fact]
    public async Task Generate_without_state_omits_state()
    {
        var client = CreateHttpsClient(_factory);
        await RegisterAndSignInAsync(client, $"gen-nost-{Tag()}");
        var clientId = await SeedClientAsync(_factory);

        var response = await client.PostAsJsonAsync(GenerateUrl, new { clientId, redirectUri = Callback });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var query = QueryHelpers.ParseQuery(new Uri(await RedirectUrlAsync(response)).Query);
        Assert.Equal(new[] { "code" }, query.Keys);
    }

    [Fact]
    public async Task Registered_redirect_uri_query_is_kept()
    {
        var client = CreateHttpsClient(_factory);
        await RegisterAndSignInAsync(client, $"gen-qry-{Tag()}");
        const string withQuery = "https://app.example.com/cb?tenant=a";
        var clientId = await SeedClientAsync(_factory, redirectUris: [Callback, withQuery]);

        var response = await client.PostAsJsonAsync(GenerateUrl, new { clientId, redirectUri = withQuery, state = "s1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var redirectUrl = await RedirectUrlAsync(response);
        Assert.StartsWith(withQuery + "&code=", redirectUrl);
        var query = QueryHelpers.ParseQuery(new Uri(redirectUrl).Query);
        Assert.Equal("a", query["tenant"].ToString());
        Assert.Equal("s1", query["state"].ToString());
    }

    [Fact]
    public async Task No_session_cookie_returns_401_not_signed_in()
    {
        var client = CreateHttpsClient(_factory);
        var clientId = await SeedClientAsync(_factory);
        var before = await TotalsAsync(_factory);

        var response = await client.PostAsJsonAsync(GenerateUrl, new { clientId, redirectUri = Callback });

        await AssertNotSignedInAsync(response);
        Assert.Equal(before, await TotalsAsync(_factory));
    }

    [Fact]
    public async Task Session_is_checked_before_client()
    {
        var client = CreateHttpsClient(_factory);

        var response = await client.PostAsJsonAsync(GenerateUrl, new { clientId = $"no-such-client-{Tag()}", redirectUri = Callback });

        await AssertNotSignedInAsync(response);
    }

    [Theory]
    [InlineData("/api/end-users/generate")]
    [InlineData("/api/end-users/sign-in")]
    public async Task Non_json_body_is_rejected_with_415_and_writes_nothing(string url)
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"gen-415-{Tag()}");
        var clientId = await SeedClientAsync(_factory);
        var before = await TotalsAsync(_factory);
        var sessionsBefore = (await SessionsForAsync(_factory, id)).Count;

        var body = url.EndsWith("generate", StringComparison.Ordinal)
            ? JsonSerializer.Serialize(new { clientId, redirectUri = Callback })
            : JsonSerializer.Serialize(new { login = "x", password = "password1" });
        var response = await client.PostAsync(url, new StringContent(body, System.Text.Encoding.UTF8, "text/plain"));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Equal(before, await TotalsAsync(_factory));
        Assert.Equal(sessionsBefore, (await SessionsForAsync(_factory, id)).Count);
    }

    [Fact]
    public async Task Unknown_session_token_returns_401_not_signed_in()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });
        var clientId = await SeedClientAsync(_factory);

        using var request = new HttpRequestMessage(HttpMethod.Post, GenerateUrl)
        {
            Content = JsonContent.Create(new { clientId, redirectUri = Callback }),
        };
        request.Headers.Add("Cookie", $"{SessionCookie}={TokenHasher.GenerateOpaqueToken()}");
        var response = await client.SendAsync(request);

        await AssertNotSignedInAsync(response);
    }

    public static TheoryData<string> DeadSessions => new() { "expired", "revoked", "inactive", "deleted" };

    [Theory]
    [MemberData(nameof(DeadSessions))]
    public async Task Dead_session_or_user_returns_401_and_issues_no_code(string kind)
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"gen-dead-{Tag()}");
        var clientId = await SeedClientAsync(_factory);

        switch (kind)
        {
            case "expired":
                await UpdateSessionsAsync(_factory, id, s => s.ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1));
                break;
            case "revoked":
                await UpdateSessionsAsync(_factory, id, s => s.RevokedAt = DateTimeOffset.UtcNow);
                break;
            case "inactive":
                await SetActiveAsync(_factory, id, isActive: false);
                break;
            case "deleted":
                await SoftDeleteAsync(_factory, id);
                break;
        }

        var response = await client.PostAsJsonAsync(GenerateUrl, new { clientId, redirectUri = Callback });

        await AssertNotSignedInAsync(response);
        Assert.Empty(await CodesForAsync(_factory, id));
    }

    [Theory]
    [InlineData(Callback + "/evil")]
    [InlineData("HTTPS://APP.EXAMPLE.COM/callback")]
    [InlineData(Callback + "/")]
    [InlineData(Callback + "?x=1")]
    [InlineData(Callback + "#x")]
    public async Task Mismatched_redirect_uri_returns_400_and_issues_no_code(string redirectUri)
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"gen-ruri-{Tag()}");
        var clientId = await SeedClientAsync(_factory);

        var response = await client.PostAsJsonAsync(GenerateUrl, new { clientId, redirectUri });

        await AssertBadRequestAsync(response, "Invalid client or redirect URI.");
        Assert.Empty(await CodesForAsync(_factory, id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Unknown_or_disabled_client_returns_400_and_issues_no_code(bool exists)
    {
        var client = CreateHttpsClient(_factory);
        var id = await RegisterAndSignInAsync(client, $"gen-cl-{Tag()}");
        var clientId = exists ? await SeedClientAsync(_factory, isEnabled: false) : $"no-such-client-{Tag()}";

        var response = await client.PostAsJsonAsync(GenerateUrl, new { clientId, redirectUri = Callback });

        await AssertBadRequestAsync(response, "Invalid client or redirect URI.");
        Assert.Empty(await CodesForAsync(_factory, id));
    }

    public static TheoryData<string?, string?, string?> InvalidPayloads => new()
    {
        { null, Callback, null },
        { "   ", Callback, null },
        { "client", null, null },
        { "client", "   ", null },
        { new string('c', 129), Callback, null },
        { "client", "https://app.example.com/" + new string('p', 2049 - 24), null },
        { "client", Callback, new string('s', 513) },
    };

    [Theory]
    [MemberData(nameof(InvalidPayloads))]
    public async Task Invalid_payload_returns_400_and_writes_nothing(string? clientId, string? redirectUri, string? state)
    {
        var client = CreateHttpsClient(_factory);
        await RegisterAndSignInAsync(client, $"gen-bad-{Tag()}");
        var before = await TotalsAsync(_factory);

        var response = await client.PostAsJsonAsync(GenerateUrl, new { clientId, redirectUri, state });

        await AssertBadRequestAsync(response, "Invalid generate payload.");
        Assert.Equal(before, await TotalsAsync(_factory));
    }

    private static async Task AssertNotSignedInAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Single(doc.RootElement.EnumerateObject());
        Assert.Equal("Not signed in.", doc.RootElement.GetProperty("error").GetString());
    }

    private static async Task<string> RedirectUrlAsync(HttpResponseMessage response)
    {
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return doc.RootElement.GetProperty("redirectUrl").GetString()!;
    }
}
