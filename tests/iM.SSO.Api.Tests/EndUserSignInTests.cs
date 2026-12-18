using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Security;
using static iM.SSO.Api.Tests.EndUserTestData;

namespace iM.SSO.Api.Tests;

public sealed class EndUserSignInTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string SignInUrl = "/api/end-users/sign-in";
    private readonly AuthWebApplicationFactory _factory;

    public EndUserSignInTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Sign_in_by_username_returns_four_fields_and_logs_null_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-user-{tag}", $"si-user-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"  SI-USER-{tag.ToUpperInvariant()}  ",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(4, root.EnumerateObject().Count());
        Assert.Equal(id, Guid.Parse(root.GetProperty("id").GetString()!));
        Assert.Equal($"si-user-{tag}", root.GetProperty("userName").GetString());
        Assert.Equal($"si-user-{tag}@example.com", root.GetProperty("email").GetString());
        Assert.Equal("Sign In User", root.GetProperty("displayName").GetString());

        var log = Assert.Single(await LogsForAsync(_factory, id));
        Assert.True(log.Succeeded);
        Assert.Null(log.FailureReason);
        Assert.Null(log.ClientId);
        Assert.False(string.IsNullOrWhiteSpace(log.IpAddress));
        Assert.True(log.OccurredAt > DateTimeOffset.UtcNow.AddMinutes(-1));
        Assert.Empty(await CodesForAsync(_factory, id));
    }

    [Fact]
    public async Task Sign_in_sets_http_only_session_cookie_and_stores_hashed_session()
    {
        var client = CreateHttpsClient(_factory);
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-sess-{tag}", $"si-sess-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-sess-{tag}",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var header = Assert.Single(response.Headers.GetValues("Set-Cookie"), v => v.StartsWith(SessionCookie + "=", StringComparison.Ordinal))
            .ToLowerInvariant();
        Assert.Contains("httponly", header);
        Assert.Contains("secure", header);
        Assert.Contains("samesite=lax", header);
        Assert.Contains("path=/api/end-users", header);
        Assert.Contains("expires=", header);

        var token = SessionTokenFrom(response)!;
        Assert.Equal(43, token.Length);
        var session = Assert.Single(await SessionsForAsync(_factory, id));
        Assert.Equal(TokenHasher.Hash(token), session.TokenHash);
        Assert.Null(session.RevokedAt);
        Assert.Equal(TimeSpan.FromHours(8), session.ExpiresAt - session.CreatedAt);
        Assert.True(session.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task Failed_sign_in_sets_no_cookie_and_creates_no_session()
    {
        var client = CreateHttpsClient(_factory);
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-nos-{tag}", $"si-nos-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-nos-{tag}",
            password = "wrong-password",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Null(SessionTokenFrom(response));
        Assert.Empty(await SessionsForAsync(_factory, id));
    }

    [Fact]
    public async Task Sign_in_by_email_returns_200()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-mail-{tag}", $"si-mail-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"SI-MAIL-{tag.ToUpperInvariant()}@EXAMPLE.COM",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(id, Guid.Parse(doc.RootElement.GetProperty("id").GetString()!));
        Assert.Single(await LogsForAsync(_factory, id));
    }

    [Fact]
    public async Task Sign_in_trims_password_like_registration()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-trim-{tag}", $"si-trim-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-trim-{tag}",
            password = "  password1  ",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Client_fields_sent_to_sign_in_are_ignored()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-extra-{tag}", $"si-extra-{tag}@example.com");
        var clientId = await SeedClientAsync(_factory);

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-extra-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
            state = "s1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(4, doc.RootElement.EnumerateObject().Count());
        Assert.Null(Assert.Single(await LogsForAsync(_factory, id)).ClientId);
        Assert.Empty(await CodesForAsync(_factory, id));
    }

    [Fact]
    public async Task Wrong_password_returns_401_and_logs_bad_password()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-bad-{tag}", $"si-bad-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-bad-{tag}",
            password = "wrong-password",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(_factory, id));
        Assert.False(log.Succeeded);
        Assert.Equal("bad_password", log.FailureReason);
        Assert.Null(log.ClientId);
    }

    [Fact]
    public async Task Inactive_end_user_returns_401_and_logs_inactive()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-off-{tag}", $"si-off-{tag}@example.com");
        await SetActiveAsync(_factory, id, isActive: false);

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-off-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(_factory, id));
        Assert.False(log.Succeeded);
        Assert.Equal("inactive", log.FailureReason);
    }

    [Fact]
    public async Task Unknown_login_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var before = await TotalsAsync(_factory);

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"nobody-{Tag()}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Equal(before, await TotalsAsync(_factory));
    }

    [Fact]
    public async Task Soft_deleted_end_user_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-gone-{tag}", $"si-gone-{tag}@example.com");
        await SoftDeleteAsync(_factory, id);

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-gone-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Empty(await LogsForAsync(_factory, id));
    }

    [Theory]
    [InlineData("", "password1")]
    [InlineData("   ", "password1")]
    [InlineData("someone", "")]
    [InlineData("someone", "   ")]
    public async Task Invalid_payload_returns_400_and_writes_nothing(string login, string password)
    {
        var client = _factory.CreateClient();
        var before = await TotalsAsync(_factory);

        var response = await client.PostAsJsonAsync(SignInUrl, new { login, password });

        await AssertBadRequestAsync(response, "Invalid sign-in payload.");
        Assert.Equal(before, await TotalsAsync(_factory));
    }

    [Fact]
    public async Task End_user_sign_in_does_not_break_operator_sign_in()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-op-{tag}", $"si-op-{tag}@example.com");

        var endUser = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-op-{tag}",
            password = "password1",
        });
        Assert.Equal(HttpStatusCode.OK, endUser.StatusCode);

        var operatorSignIn = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        Assert.Equal(HttpStatusCode.OK, operatorSignIn.StatusCode);
    }
}
