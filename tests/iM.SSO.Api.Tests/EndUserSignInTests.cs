using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class EndUserSignInTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string SignInUrl = "/api/end-users/sign-in";
    private const string Callback = "https://app.example.com/callback";
    private readonly AuthWebApplicationFactory _factory;

    public EndUserSignInTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Sign_in_without_client_returns_four_fields_and_logs_null_client()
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

        var log = Assert.Single(await LogsForAsync(id));
        Assert.True(log.Succeeded);
        Assert.Null(log.FailureReason);
        Assert.Null(log.ClientId);
        Assert.False(string.IsNullOrWhiteSpace(log.IpAddress));
        Assert.True(log.OccurredAt > DateTimeOffset.UtcNow.AddMinutes(-1));
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Sign_in_by_email_without_client_returns_200()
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
        Assert.Single(await LogsForAsync(id));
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
    public async Task Wrong_password_without_client_logs_bad_password_with_null_client()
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
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("bad_password", log.FailureReason);
        Assert.Null(log.ClientId);
    }

    [Fact]
    public async Task Sign_in_with_client_returns_redirect_url_and_stores_hashed_code()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-code-{tag}", $"si-code-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-code-{tag}",
            password = "password1",
            clientId = $"  {clientId}  ",
            redirectUri = $"  {Callback}  ",
            state = "xyz 123",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(5, root.EnumerateObject().Count());
        Assert.Equal(id, Guid.Parse(root.GetProperty("id").GetString()!));

        var redirectUrl = root.GetProperty("redirectUrl").GetString()!;
        Assert.StartsWith(Callback + "?", redirectUrl);
        var query = QueryHelpers.ParseQuery(new Uri(redirectUrl).Query);
        Assert.Equal(new[] { "code", "state" }, query.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.Equal("xyz 123", query["state"].ToString());
        var code = query["code"].ToString();
        Assert.Equal(43, code.Length);

        var row = Assert.Single(await CodesForAsync(id));
        Assert.Equal(TokenHasher.Hash(code), row.CodeHash);
        Assert.Equal(clientId, row.ClientId);
        Assert.Equal(Callback, row.RedirectUri);
        Assert.Null(row.ConsumedAt);
        Assert.Equal(TimeSpan.FromMinutes(5), row.ExpiresAt - row.CreatedAt);
        Assert.True(row.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1));

        var log = Assert.Single(await LogsForAsync(id));
        Assert.True(log.Succeeded);
        Assert.Equal(clientId, log.ClientId);
    }

    [Fact]
    public async Task Sign_in_with_client_without_state_omits_state()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-nost-{tag}", $"si-nost-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-nost-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var query = QueryHelpers.ParseQuery(new Uri(await RedirectUrlAsync(response)).Query);
        Assert.Equal(new[] { "code" }, query.Keys);
    }

    [Fact]
    public async Task Registered_redirect_uri_query_is_kept()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-qry-{tag}", $"si-qry-{tag}@example.com");
        const string withQuery = "https://app.example.com/cb?tenant=a";
        var clientId = await SeedClientAsync(redirectUris: [Callback, withQuery]);

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-qry-{tag}",
            password = "password1",
            clientId,
            redirectUri = withQuery,
            state = "s1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var redirectUrl = await RedirectUrlAsync(response);
        Assert.StartsWith(withQuery + "&code=", redirectUrl);
        var query = QueryHelpers.ParseQuery(new Uri(redirectUrl).Query);
        Assert.Equal("a", query["tenant"].ToString());
        Assert.Equal("s1", query["state"].ToString());
    }

    [Theory]
    [InlineData(Callback + "/evil")]
    [InlineData("HTTPS://APP.EXAMPLE.COM/callback")]
    [InlineData(Callback + "/")]
    [InlineData(Callback + "?x=1")]
    [InlineData(Callback + "#x")]
    public async Task Mismatched_redirect_uri_returns_401_logs_invalid_redirect_uri_and_issues_no_code(string redirectUri)
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-ruri-{tag}", $"si-ruri-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-ruri-{tag}",
            password = "password1",
            clientId,
            redirectUri,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("invalid_redirect_uri", log.FailureReason);
        Assert.Equal(clientId, log.ClientId);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Wrong_password_with_client_logs_bad_password_and_issues_no_code()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-cbad-{tag}", $"si-cbad-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-cbad-{tag}",
            password = "wrong-password",
            clientId,
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.Equal("bad_password", log.FailureReason);
        Assert.Equal(clientId, log.ClientId);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Inactive_end_user_returns_401_logs_inactive_and_issues_no_code()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-off-{tag}", $"si-off-{tag}@example.com");
        var clientId = await SeedClientAsync();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.SingleAsync(u => u.Id == id);
            row.IsActive = false;
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-off-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("inactive", log.FailureReason);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Unknown_client_returns_401_and_logs_unknown_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-nocl-{tag}", $"si-nocl-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-nocl-{tag}",
            password = "password1",
            clientId = $"no-such-client-{tag}",
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("unknown_client", log.FailureReason);
        Assert.Equal($"no-such-client-{tag}", log.ClientId);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Disabled_client_returns_401_and_logs_unknown_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-dis-{tag}", $"si-dis-{tag}@example.com");
        var clientId = await SeedClientAsync(isEnabled: false);

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-dis-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.Equal("unknown_client", log.FailureReason);
        Assert.Empty(await CodesForAsync(id));
    }

    [Fact]
    public async Task Unknown_login_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var clientId = await SeedClientAsync();
        var before = await TotalsAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"nobody-{Tag()}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Equal(before, await TotalsAsync());
    }

    [Fact]
    public async Task Soft_deleted_end_user_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-gone-{tag}", $"si-gone-{tag}@example.com");

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.SingleAsync(u => u.Id == id);
            row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-gone-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Empty(await LogsForAsync(id));
    }

    public static TheoryData<string?, string?, string?, string?, string?> InvalidPayloads => new()
    {
        { "", "password1", null, null, null },
        { "   ", "password1", null, null, null },
        { "someone", "", null, null, null },
        { "someone", "   ", null, null, null },
        { "someone", "password1", "client", null, null },
        { "someone", "password1", null, Callback, null },
        { "someone", "password1", null, null, "state" },
        { "someone", "password1", null, null, "   " },
        { "someone", "password1", new string('c', 129), Callback, null },
        { "someone", "password1", "client", "https://app.example.com/" + new string('p', 2049 - 24), null },
        { "someone", "password1", "client", Callback, new string('s', 513) },
    };

    [Theory]
    [MemberData(nameof(InvalidPayloads))]
    public async Task Invalid_payload_returns_400_and_writes_nothing(
        string? login, string? password, string? clientId, string? redirectUri, string? state)
    {
        var client = _factory.CreateClient();
        var before = await TotalsAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new { login, password, clientId, redirectUri, state });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Single(doc.RootElement.EnumerateObject());
        Assert.Equal("Invalid sign-in payload.", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal(before, await TotalsAsync());
    }

    [Fact]
    public async Task End_user_sign_in_does_not_break_operator_sign_in()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-op-{tag}", $"si-op-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var endUser = await client.PostAsJsonAsync(SignInUrl, new
        {
            login = $"si-op-{tag}",
            password = "password1",
            clientId,
            redirectUri = Callback,
        });
        Assert.Equal(HttpStatusCode.OK, endUser.StatusCode);

        var operatorSignIn = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        Assert.Equal(HttpStatusCode.OK, operatorSignIn.StatusCode);
    }

    private static string Tag() => Guid.NewGuid().ToString("N")[..8];

    private static async Task<Guid> RegisterAsync(HttpClient client, string userName, string email)
    {
        var response = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName,
            email,
            password = "password1",
            displayName = "Sign In User",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return Guid.Parse(doc.RootElement.GetProperty("id").GetString()!);
    }

    private async Task<string> SeedClientAsync(bool isEnabled = true, List<string>? redirectUris = null)
    {
        var clientId = $"si-client-{Tag()}";
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ApplicationClients.Add(new ApplicationClient
        {
            Id = Guid.NewGuid(),
            ClientId = clientId,
            Name = clientId,
            ClientSecretHash = "hash",
            RedirectUris = redirectUris ?? [Callback],
            IsEnabled = isEnabled,
        });
        await db.SaveChangesAsync();
        return clientId;
    }

    private static async Task<string> RedirectUrlAsync(HttpResponseMessage response)
    {
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return doc.RootElement.GetProperty("redirectUrl").GetString()!;
    }

    private async Task<List<EndUserSignInLog>> LogsForAsync(Guid endUserId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserSignInLogs.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    private async Task<List<EndUserAuthorizationCode>> CodesForAsync(Guid endUserId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserAuthorizationCodes.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    private async Task<(int Logs, int Codes)> TotalsAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.EndUserSignInLogs.CountAsync(), await db.EndUserAuthorizationCodes.CountAsync());
    }

    private static async Task AssertInvalidCredentialsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Single(root.EnumerateObject());
        Assert.Equal("Invalid credentials.", root.GetProperty("error").GetString());
    }
}
