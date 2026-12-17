using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Api.Features.Auth;

namespace iM.SSO.Api.Tests;

public sealed class AdminsEndpointsTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public AdminsEndpointsTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Admins_create_list_and_contract_errors_work_for_admin()
    {
        var client = await CreateAuthedClientAsync();
        var email = $"ops-{Guid.NewGuid():N}@example.com";

        var create = await client.PostAsJsonAsync("/api/admin/admins", new
        {
            email,
            name = "Ops User",
            password = "Qwerty123$",
            roleIds = Array.Empty<string>(),
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var id = createdDoc.RootElement.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));

        var list = await client.GetAsync("/api/admin/admins");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        var bad = await client.PostAsJsonAsync("/api/admin/admins", new
        {
            email = "  ",
            name = "Ops User",
            password = "short",
            roleIds = Array.Empty<string>(),
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using var badDoc = await JsonDocument.ParseAsync(await bad.Content.ReadAsStreamAsync());
        Assert.Equal("Invalid admin payload.", badDoc.RootElement.GetProperty("error").GetString());

        var duplicate = await client.PostAsJsonAsync("/api/admin/admins", new
        {
            email,
            name = "Ops User",
            password = "Qwerty123$",
            roleIds = Array.Empty<string>(),
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var duplicateDoc = await JsonDocument.ParseAsync(await duplicate.Content.ReadAsStreamAsync());
        Assert.Equal("Email already exists.", duplicateDoc.RootElement.GetProperty("error").GetString());

        var missing = await client.GetAsync($"/api/admin/admins/{Guid.NewGuid()}");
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