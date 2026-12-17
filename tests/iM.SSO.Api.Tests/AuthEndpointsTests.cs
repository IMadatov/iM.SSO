using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Shared.Auth;
using iM.SSO.Api.Features.Auth;
using iM.SSO.Api.Features.Auth.Me;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace iM.SSO.Api.Tests;

public sealed class AuthEndpointsTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public AuthEndpointsTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task SignIn_success_returns_three_token_fields_only()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = doc.RootElement;
        Assert.Equal(JsonValueKind.String, root.GetProperty("accessToken").ValueKind);
        Assert.Equal(JsonValueKind.String, root.GetProperty("refreshToken").ValueKind);
        Assert.Equal(JsonValueKind.Number, root.GetProperty("expiresIn").ValueKind);
        Assert.False(root.TryGetProperty("user", out _));
        Assert.Equal(3, root.EnumerateObject().Count());
    }

    [Fact]
    public async Task SignIn_blank_email_and_password_returns_401()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "",
            password = "",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignIn_bad_password_returns_401()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "wrong",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignIn_inactive_user_returns_401()
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            var now = DateTimeOffset.UtcNow;
            var user = new User
            {
                Id = Guid.NewGuid(),
                UserName = "inactive",
                NormalizedUserName = "INACTIVE",
                Email = "inactive@example.com",
                NormalizedEmail = "INACTIVE@EXAMPLE.COM",
                DisplayName = "Inactive",
                IsActive = false,
                CreatedAt = now,
                UpdatedAt = now,
            };
            user.PasswordHash = hasher.HashPassword(user, "Qwerty123$");
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "inactive@example.com",
            password = "Qwerty123$",
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_and_old_token_fails()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        var first = await login.Content.ReadFromJsonAsync<TokenResponse>(_json);
        Assert.NotNull(first);

        var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var second = await refresh.Content.ReadFromJsonAsync<TokenResponse>(_json);
        Assert.NotNull(second);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);

        var reuse = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
    }

    [Fact]
    public async Task Me_returns_admin_wildcard_permissions()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponse>(_json);
        Assert.NotNull(tokens);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var meResponse = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var me = await meResponse.Content.ReadFromJsonAsync<MeResponse>(_json);
        Assert.NotNull(me);
        Assert.Equal("admin@example.com", me.Email);
        Assert.Equal([Permissions.All], me.Permissions);
    }

    [Fact]
    public async Task SignOut_invalidates_refresh()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email = "admin@example.com",
            password = "Qwerty123$",
        });
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponse>(_json);
        Assert.NotNull(tokens);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var signOut = await client.PostAsync("/api/auth/sign-out", null);
        Assert.Equal(HttpStatusCode.OK, signOut.StatusCode);

        var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = tokens.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_empty_email_returns_200()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email = "" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_returns_501()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            token = "token",
            password = "Qwerty123$",
        });

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Fact]
    public async Task SignOut_without_bearer_returns_401()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsync("/api/auth/sign-out", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
