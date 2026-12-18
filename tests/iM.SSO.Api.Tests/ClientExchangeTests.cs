using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static iM.SSO.Api.Tests.EndUserTestData;

namespace iM.SSO.Api.Tests;

public sealed class ClientExchangeTests : IClassFixture<AuthWebApplicationFactory>
{
    private const string ExchangeUrl = "/api/clients/exchange";
    private readonly AuthWebApplicationFactory _factory;

    public ClientExchangeTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Exchange_returns_only_profile_and_consumes_code()
    {
        var (clientId, secret) = await SeedClientWithSecretAsync();
        var userName = $"ex-ok-{Tag()}";
        var (endUserId, code) = await SignInAndGenerateAsync(userName, clientId);

        var response = await ExchangeAsync(clientId, $"  {secret}  ", $"  {code}  ", $"  {Callback}  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(
            new[] { "displayName", "email", "id", "userName" },
            root.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(endUserId, root.GetProperty("id").GetGuid());
        Assert.Equal(userName, root.GetProperty("userName").GetString());
        Assert.Equal($"{userName}@example.com", root.GetProperty("email").GetString());

        Assert.NotNull(Assert.Single(await CodesForAsync(_factory, endUserId)).ConsumedAt);
    }

    [Fact]
    public async Task Code_works_only_once()
    {
        var (clientId, secret) = await SeedClientWithSecretAsync();
        var (_, code) = await SignInAndGenerateAsync($"ex-once-{Tag()}", clientId);

        Assert.Equal(HttpStatusCode.OK, (await ExchangeAsync(clientId, secret, code, Callback)).StatusCode);
        await AssertBadRequestAsync(await ExchangeAsync(clientId, secret, code, Callback), "Invalid or expired code.");
    }

    [Fact]
    public async Task Wrong_secret_returns_401_and_leaves_code_usable()
    {
        var (clientId, secret) = await SeedClientWithSecretAsync();
        var (endUserId, code) = await SignInAndGenerateAsync($"ex-badsecret-{Tag()}", clientId);

        await AssertInvalidClientAsync(await ExchangeAsync(clientId, secret + "x", code, Callback));
        Assert.Null(Assert.Single(await CodesForAsync(_factory, endUserId)).ConsumedAt);
        Assert.Equal(HttpStatusCode.OK, (await ExchangeAsync(clientId, secret, code, Callback)).StatusCode);
    }

    [Fact]
    public async Task Disabled_client_returns_401()
    {
        var (clientId, secret) = await SeedClientWithSecretAsync();
        var (_, code) = await SignInAndGenerateAsync($"ex-disabled-{Tag()}", clientId);
        await SetClientEnabledAsync(clientId, false);

        await AssertInvalidClientAsync(await ExchangeAsync(clientId, secret, code, Callback));
    }

    [Fact]
    public async Task Another_client_cannot_use_the_code()
    {
        var (clientId, _) = await SeedClientWithSecretAsync();
        var (otherId, otherSecret) = await SeedClientWithSecretAsync();
        var (endUserId, code) = await SignInAndGenerateAsync($"ex-other-{Tag()}", clientId);

        await AssertBadRequestAsync(await ExchangeAsync(otherId, otherSecret, code, Callback), "Invalid or expired code.");
        Assert.Null(Assert.Single(await CodesForAsync(_factory, endUserId)).ConsumedAt);
    }

    [Fact]
    public async Task Different_redirect_uri_returns_400()
    {
        var (clientId, secret) = await SeedClientWithSecretAsync();
        var (_, code) = await SignInAndGenerateAsync($"ex-redirect-{Tag()}", clientId);

        await AssertBadRequestAsync(
            await ExchangeAsync(clientId, secret, code, Callback + "/other"),
            "Invalid or expired code.");
    }

    [Fact]
    public async Task Expired_code_returns_400()
    {
        var (clientId, secret) = await SeedClientWithSecretAsync();
        var (endUserId, code) = await SignInAndGenerateAsync($"ex-expired-{Tag()}", clientId);
        await UpdateCodesAsync(endUserId, c => c.ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1));

        await AssertBadRequestAsync(await ExchangeAsync(clientId, secret, code, Callback), "Invalid or expired code.");
    }

    [Fact]
    public async Task Inactive_end_user_returns_400()
    {
        var (clientId, secret) = await SeedClientWithSecretAsync();
        var (endUserId, code) = await SignInAndGenerateAsync($"ex-inactive-{Tag()}", clientId);
        await SetActiveAsync(_factory, endUserId, false);

        await AssertBadRequestAsync(await ExchangeAsync(clientId, secret, code, Callback), "Invalid or expired code.");
    }

    [Theory]
    [InlineData(null, "s", "c", Callback)]
    [InlineData("id", "  ", "c", Callback)]
    [InlineData("id", "s", null, Callback)]
    [InlineData("id", "s", "c", "")]
    public async Task Invalid_payload_returns_400(string? clientId, string? secret, string? code, string? redirectUri)
    {
        await AssertBadRequestAsync(await ExchangeAsync(clientId, secret, code, redirectUri), "Invalid exchange payload.");
    }

    [Fact]
    public async Task Concurrent_consume_of_same_code_fails_for_the_second_writer()
    {
        var (clientId, _) = await SeedClientWithSecretAsync();
        var (endUserId, _) = await SignInAndGenerateAsync($"ex-race-{Tag()}", clientId);

        await using var scopeA = _factory.Services.CreateAsyncScope();
        await using var scopeB = _factory.Services.CreateAsyncScope();
        var dbA = scopeA.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbB = scopeB.ServiceProvider.GetRequiredService<AppDbContext>();
        var a = await dbA.EndUserAuthorizationCodes.SingleAsync(c => c.EndUserId == endUserId);
        var b = await dbB.EndUserAuthorizationCodes.SingleAsync(c => c.EndUserId == endUserId);

        a.ConsumedAt = DateTimeOffset.UtcNow;
        await dbA.SaveChangesAsync();
        b.ConsumedAt = DateTimeOffset.UtcNow;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveChangesAsync());
    }

    private Task<HttpResponseMessage> ExchangeAsync(string? clientId, string? clientSecret, string? code, string? redirectUri) =>
        CreateHttpsClient(_factory).PostAsJsonAsync(ExchangeUrl, new { clientId, clientSecret, code, redirectUri });

    private async Task<(Guid EndUserId, string Code)> SignInAndGenerateAsync(string userName, string clientId)
    {
        var client = CreateHttpsClient(_factory);
        var endUserId = await RegisterAndSignInAsync(client, userName);
        var response = await client.PostAsJsonAsync("/api/end-users/generate", new { clientId, redirectUri = Callback });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var redirectUrl = doc.RootElement.GetProperty("redirectUrl").GetString()!;
        return (endUserId, QueryHelpers.ParseQuery(new Uri(redirectUrl).Query)["code"].ToString());
    }

    private async Task<(string ClientId, string Secret)> SeedClientWithSecretAsync()
    {
        var clientId = await SeedClientAsync(_factory);
        var secret = ClientSecretGenerator.Create();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationClient>>();
        var row = await db.ApplicationClients.SingleAsync(c => c.ClientId == clientId);
        row.ClientSecretHash = hasher.HashPassword(row, secret);
        await db.SaveChangesAsync();
        return (clientId, secret);
    }

    private async Task SetClientEnabledAsync(string clientId, bool isEnabled)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.ApplicationClients.SingleAsync(c => c.ClientId == clientId)).IsEnabled = isEnabled;
        await db.SaveChangesAsync();
    }

    private async Task UpdateCodesAsync(Guid endUserId, Action<EndUserAuthorizationCode> update)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var code in await db.EndUserAuthorizationCodes.Where(c => c.EndUserId == endUserId).ToListAsync())
        {
            update(code);
        }

        await db.SaveChangesAsync();
    }

    private static async Task AssertInvalidClientAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Single(doc.RootElement.EnumerateObject());
        Assert.Equal("Invalid client credentials.", doc.RootElement.GetProperty("error").GetString());
    }
}
