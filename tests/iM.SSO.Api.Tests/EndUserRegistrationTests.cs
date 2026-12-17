using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class EndUserRegistrationTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public EndUserRegistrationTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_success_returns_201_and_stores_password_hash()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "  pat-success  ",
            email = "  Pat.Success@Example.com  ",
            password = "password1",
            displayName = "  Pat Success  ",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(4, root.EnumerateObject().Count());
        Assert.True(Guid.TryParse(root.GetProperty("id").GetString(), out var id));
        Assert.Equal("pat-success", root.GetProperty("userName").GetString());
        Assert.Equal("Pat.Success@Example.com", root.GetProperty("email").GetString());
        Assert.Equal("Pat Success", root.GetProperty("displayName").GetString());
        Assert.False(root.TryGetProperty("password", out _));
        Assert.False(root.TryGetProperty("passwordHash", out _));
        Assert.False(root.TryGetProperty("accessToken", out _));

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<EndUser>>();
        var row = await db.EndUsers.SingleAsync(u => u.Id == id);
        Assert.Equal("pat-success", row.UserName);
        Assert.Equal("PAT-SUCCESS", row.NormalizedUserName);
        Assert.Equal("Pat.Success@Example.com", row.Email);
        Assert.Equal("PAT.SUCCESS@EXAMPLE.COM", row.NormalizedEmail);
        Assert.Equal("Pat Success", row.DisplayName);
        Assert.True(row.IsActive);
        Assert.NotEqual("password1", row.PasswordHash);
        Assert.Equal(
            PasswordVerificationResult.Success,
            hasher.VerifyHashedPassword(row, row.PasswordHash, "password1"));
        Assert.Equal(0, await db.EndUserSignInLogs.CountAsync());
    }

    [Theory]
    [InlineData("ab", "valid.user@example.com", "password1", "Name")]
    [InlineData("valid-user", "not-an-email", "password1", "Name")]
    [InlineData("valid-user", "valid.user@example.com", "short", "Name")]
    [InlineData("valid-user", "valid.user@example.com", "password1", "")]
    [InlineData("valid-user", "has space@example.com", "password1", "Name")]
    [InlineData("valid-user", "two@@example.com", "password1", "Name")]
    public async Task Register_invalid_payload_returns_400(
        string userName,
        string email,
        string password,
        string displayName)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName,
            email,
            password,
            displayName,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("Invalid registration payload.", doc.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Register_duplicate_username_returns_409()
    {
        var client = _factory.CreateClient();
        var first = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "dup-user",
            email = "dup-user-1@example.com",
            password = "password1",
            displayName = "Dup User",
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "DUP-USER",
            email = "dup-user-2@example.com",
            password = "password1",
            displayName = "Dup User Two",
        });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await second.Content.ReadAsStreamAsync());
        Assert.Equal("Username already exists.", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal("userName", doc.RootElement.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_duplicate_email_returns_409()
    {
        var client = _factory.CreateClient();
        var first = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "dup-email-1",
            email = "dup.email@example.com",
            password = "password1",
            displayName = "Dup Email",
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "dup-email-2",
            email = "DUP.EMAIL@EXAMPLE.COM",
            password = "password1",
            displayName = "Dup Email Two",
        });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await second.Content.ReadAsStreamAsync());
        Assert.Equal("Email already exists.", doc.RootElement.GetProperty("error").GetString());
        Assert.Equal("email", doc.RootElement.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_soft_deleted_username_returns_409()
    {
        var client = _factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "gone-user",
            email = "gone-user@example.com",
            password = "password1",
            displayName = "Gone User",
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await created.Content.ReadAsStreamAsync());
        var id = Guid.Parse(createdDoc.RootElement.GetProperty("id").GetString()!);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.IgnoreQueryFilters().SingleAsync(u => u.Id == id);
            row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
            await db.SaveChangesAsync();
        }

        var again = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "gone-user",
            email = "gone-user-new@example.com",
            password = "password1",
            displayName = "Gone User Again",
        });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await again.Content.ReadAsStreamAsync());
        Assert.Equal("userName", doc.RootElement.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_soft_deleted_email_returns_409()
    {
        var client = _factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "gone-email",
            email = "gone.email@example.com",
            password = "password1",
            displayName = "Gone Email",
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await created.Content.ReadAsStreamAsync());
        var id = Guid.Parse(createdDoc.RootElement.GetProperty("id").GetString()!);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.EndUsers.IgnoreQueryFilters().SingleAsync(u => u.Id == id);
            row.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
            await db.SaveChangesAsync();
        }

        var again = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "gone-email-new",
            email = "gone.email@example.com",
            password = "password1",
            displayName = "Gone Email Again",
        });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await again.Content.ReadAsStreamAsync());
        Assert.Equal("email", doc.RootElement.GetProperty("field").GetString());
    }

    [Fact]
    public async Task Register_does_not_break_operator_sign_in()
    {
        var client = _factory.CreateClient();
        var register = await client.PostAsJsonAsync("/api/end-users/register", new
        {
            userName = "still-operator",
            email = "still-operator@example.com",
            password = "password1",
            displayName = "Still Operator",
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var signIn = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
    }
}