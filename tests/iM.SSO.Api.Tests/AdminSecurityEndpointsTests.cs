using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Api.Features.Auth;

namespace iM.SSO.Api.Tests;

public sealed class AdminSecurityEndpointsTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public AdminSecurityEndpointsTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Admin_security_password_roles_and_block_work_for_admin()
    {
        var client = await CreateAuthedClientAsync();
        var email = $"sec-{Guid.NewGuid():N}@example.com";

        var create = await client.PostAsJsonAsync("/api/admin/admins", new
        {
            email,
            name = "Sec User",
            password = "Qwerty123$",
            roleIds = Array.Empty<string>(),
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var id = createdDoc.RootElement.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));

        var password = await client.PutAsJsonAsync($"/api/admin/admins/{id}/password", new { password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, password.StatusCode);
        using var passwordDoc = await JsonDocument.ParseAsync(await password.Content.ReadAsStreamAsync());
        Assert.Equal("Invalid password.", passwordDoc.RootElement.GetProperty("error").GetString());

        var roles = await client.PutAsJsonAsync($"/api/admin/admins/{id}/role", new { roleIds = new[] { Guid.NewGuid().ToString() } });
        Assert.Equal(HttpStatusCode.BadRequest, roles.StatusCode);
        using var rolesDoc = await JsonDocument.ParseAsync(await roles.Content.ReadAsStreamAsync());
        Assert.Equal("One or more roles were not found.", rolesDoc.RootElement.GetProperty("error").GetString());

        var block = await client.PutAsJsonAsync($"/api/admin/admins/{id}/block", new { isBlocked = true });
        Assert.Equal(HttpStatusCode.OK, block.StatusCode);

        var get = await client.GetAsync($"/api/admin/admins/{id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        using var getDoc = await JsonDocument.ParseAsync(await get.Content.ReadAsStreamAsync());
        Assert.True(getDoc.RootElement.GetProperty("isBlocked").GetBoolean());
    }

    private async Task<HttpClient> CreateAuthedClientAsync()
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
        return client;
    }
}