using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class EndUserSignInTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string SignInUrl = "/api/end-users/sign-in";
    private readonly AuthWebApplicationFactory _factory;

    public EndUserSignInTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Sign_in_by_username_returns_200_profile_and_logs_success()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-user-{tag}", $"si-user-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId = $"  {clientId}  ",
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
        Assert.Equal(clientId, log.ClientId);
        Assert.False(string.IsNullOrWhiteSpace(log.IpAddress));
        Assert.True(log.OccurredAt > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task Sign_in_by_email_returns_200()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-mail-{tag}", $"si-mail-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"SI-MAIL-{tag.ToUpperInvariant()}@EXAMPLE.COM",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal(id, Guid.Parse(doc.RootElement.GetProperty("id").GetString()!));
    }

    [Fact]
    public async Task Sign_in_trims_password_like_registration()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        await RegisterAsync(client, $"si-trim-{tag}", $"si-trim-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-trim-{tag}",
            password = "  password1  ",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_returns_401_and_logs_bad_password()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-bad-{tag}", $"si-bad-{tag}@example.com");
        var clientId = await SeedClientAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-bad-{tag}",
            password = "wrong-password",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("bad_password", log.FailureReason);
        Assert.Equal(clientId, log.ClientId);
    }

    [Fact]
    public async Task Inactive_end_user_returns_401_and_logs_inactive()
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
            clientId,
            login = $"si-off-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("inactive", log.FailureReason);
    }

    [Fact]
    public async Task Unknown_client_returns_401_and_logs_unknown_client()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-nocl-{tag}", $"si-nocl-{tag}@example.com");

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId = $"no-such-client-{tag}",
            login = $"si-nocl-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.False(log.Succeeded);
        Assert.Equal("unknown_client", log.FailureReason);
        Assert.Equal($"no-such-client-{tag}", log.ClientId);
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
            clientId,
            login = $"si-dis-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        var log = Assert.Single(await LogsForAsync(id));
        Assert.Equal("unknown_client", log.FailureReason);
    }

    [Fact]
    public async Task Unknown_login_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var clientId = await SeedClientAsync();
        var before = await TotalLogsAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"nobody-{Tag()}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Equal(before, await TotalLogsAsync());
    }

    [Fact]
    public async Task Soft_deleted_end_user_returns_401_and_writes_no_log()
    {
        var client = _factory.CreateClient();
        var tag = Tag();
        var id = await RegisterAsync(client, $"si-gone-{tag}", $"si-gone-{tag}@example.com");
        var clientId = await SeedClientAsync();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.SingleAsync(u => u.Id == id);
            row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
            await db.SaveChangesAsync();
        }

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId,
            login = $"si-gone-{tag}",
            password = "password1",
        });

        await AssertInvalidCredentialsAsync(response);
        Assert.Empty(await LogsForAsync(id));
    }

    [Theory]
    [InlineData("", "someone", "password1")]
    [InlineData("   ", "someone", "password1")]
    [InlineData("client", "", "password1")]
    [InlineData("client", "   ", "password1")]
    [InlineData("client", "someone", "")]
    [InlineData("client", "someone", "   ")]
    public async Task Invalid_payload_returns_400_and_writes_no_log(string clientId, string login, string password)
    {
        var client = _factory.CreateClient();
        var before = await TotalLogsAsync();

        var response = await client.PostAsJsonAsync(SignInUrl, new { clientId, login, password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("Invalid sign-in payload.", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal(before, await TotalLogsAsync());
    }

    [Fact]
    public async Task Client_id_longer_than_128_returns_400()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(SignInUrl, new
        {
            clientId = new string('c', 129),
            login = "someone",
            password = "password1",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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
            clientId,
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

    private async Task<string> SeedClientAsync(bool isEnabled = true)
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
            IsEnabled = isEnabled,
        });
        await db.SaveChangesAsync();
        return clientId;
    }

    private async Task<List<EndUserSignInLog>> LogsForAsync(Guid endUserId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserSignInLogs.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    private async Task<int> TotalLogsAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserSignInLogs.CountAsync();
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
