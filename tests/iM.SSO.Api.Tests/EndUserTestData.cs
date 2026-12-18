using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

internal static class EndUserTestData
{
    public const string Callback = "https://app.example.com/callback";

    public const string SessionCookie = "imsso_session";

    public static string Tag() => Guid.NewGuid().ToString("N")[..8];

    public static HttpClient CreateHttpsClient(AuthWebApplicationFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public static async Task<Guid> RegisterAndSignInAsync(HttpClient client, string userName)
    {
        var id = await RegisterAsync(client, userName, $"{userName}@example.com");
        var response = await client.PostAsJsonAsync("/api/end-users/sign-in", new { login = userName, password = "password1" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return id;
    }

    public static string? SessionTokenFrom(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values
                .Select(v => v.Split(';')[0])
                .Where(v => v.StartsWith(SessionCookie + "=", StringComparison.Ordinal))
                .Select(v => v[(SessionCookie.Length + 1)..])
                .SingleOrDefault()
            : null;

    public static async Task<List<EndUserSession>> SessionsForAsync(AuthWebApplicationFactory factory, Guid endUserId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserSessions.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    public static async Task UpdateSessionsAsync(AuthWebApplicationFactory factory, Guid endUserId, Action<EndUserSession> update)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var session in await db.EndUserSessions.Where(x => x.EndUserId == endUserId).ToListAsync())
        {
            update(session);
        }

        await db.SaveChangesAsync();
    }

    public static async Task<Guid> RegisterAsync(HttpClient client, string userName, string email)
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

    public static async Task<string> SeedClientAsync(
        AuthWebApplicationFactory factory,
        bool isEnabled = true,
        List<string>? redirectUris = null)
    {
        var clientId = $"si-client-{Tag()}";
        await using var scope = factory.Services.CreateAsyncScope();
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

    public static async Task SetActiveAsync(AuthWebApplicationFactory factory, Guid endUserId, bool isActive)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.EndUsers.SingleAsync(u => u.Id == endUserId);
        row.IsActive = isActive;
        await db.SaveChangesAsync();
    }

    public static async Task SoftDeleteAsync(AuthWebApplicationFactory factory, Guid endUserId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.EndUsers.SingleAsync(u => u.Id == endUserId);
        row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
        await db.SaveChangesAsync();
    }

    public static async Task<List<EndUserSignInLog>> LogsForAsync(AuthWebApplicationFactory factory, Guid endUserId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserSignInLogs.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    public static async Task<List<EndUserAuthorizationCode>> CodesForAsync(AuthWebApplicationFactory factory, Guid endUserId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.EndUserAuthorizationCodes.AsNoTracking()
            .Where(x => x.EndUserId == endUserId)
            .ToListAsync();
    }

    public static async Task<(int Logs, int Codes)> TotalsAsync(AuthWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.EndUserSignInLogs.CountAsync(), await db.EndUserAuthorizationCodes.CountAsync());
    }

    public static async Task AssertInvalidCredentialsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Single(root.EnumerateObject());
        Assert.Equal("Invalid credentials.", root.GetProperty("error").GetString());
    }

    public static async Task AssertBadRequestAsync(HttpResponseMessage response, string error)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Single(doc.RootElement.EnumerateObject());
        Assert.Equal(error, doc.RootElement.GetProperty("error").GetString());
    }
}
