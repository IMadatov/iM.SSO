using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Api.Features.Auth;

namespace iM.SSO.Api.Tests;

public sealed class AdminSessionsEndpointsTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public AdminSessionsEndpointsTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Admin_sessions_list_and_revoke_contract_work_for_admin()
    {
        var client = await CreateAuthedClientAsync();

        var me = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var meDoc = await JsonDocument.ParseAsync(await me.Content.ReadAsStreamAsync());
        var id = meDoc.RootElement.GetProperty("id").GetString();

        var sessions = await client.GetAsync($"/api/admin/admins/{id}/sessions");
        Assert.Equal(HttpStatusCode.OK, sessions.StatusCode);

        var missing = await client.DeleteAsync($"/api/admin/admins/{id}/sessions/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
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