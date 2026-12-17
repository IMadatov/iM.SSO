using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Shared.Auth;
using iM.SSO.Api.Features.Auth;

namespace iM.SSO.Api.Tests;

public sealed class RolesEndpointsTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public RolesEndpointsTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Roles_crud_and_permissions_catalog_work_for_admin()
    {
        var client = await CreateAuthedClientAsync();

        var catalog = await client.GetAsync("/api/admin/permissions");
        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        var groups = await catalog.Content.ReadFromJsonAsync<PermissionGroup[]>(_json);
        Assert.NotNull(groups);
        Assert.Contains(groups, g => g.Resource == "role");

        var create = await client.PostAsJsonAsync("/api/admin/roles", new
        {
            name = "Editors",
            permissions = new[] { Permissions.EventsRead, Permissions.AdminRead },
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var id = createdDoc.RootElement.GetProperty("id").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));

        var list = await client.GetAsync("/api/admin/roles");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listDoc = await JsonDocument.ParseAsync(await list.Content.ReadAsStreamAsync());
        Assert.True(listDoc.RootElement.GetArrayLength() >= 3);

        var bad = await client.PostAsJsonAsync("/api/admin/roles", new
        {
            name = "Bad",
            permissions = new[] { "not.real" },
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using var badDoc = await JsonDocument.ParseAsync(await bad.Content.ReadAsStreamAsync());
        Assert.Equal("Unknown permission: not.real", badDoc.RootElement.GetProperty("error").GetString());

        var blank = await client.PostAsJsonAsync("/api/admin/roles", new
        {
            name = "  ",
            permissions = Array.Empty<string>(),
        });
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        using var blankDoc = await JsonDocument.ParseAsync(await blank.Content.ReadAsStreamAsync());
        Assert.Equal("Name is required.", blankDoc.RootElement.GetProperty("error").GetString());

        var duplicate = await client.PostAsJsonAsync("/api/admin/roles", new
        {
            name = "Editors",
            permissions = new[] { Permissions.EventsRead },
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var duplicateDoc = await JsonDocument.ParseAsync(await duplicate.Content.ReadAsStreamAsync());
        Assert.Equal("Role name already exists.", duplicateDoc.RootElement.GetProperty("error").GetString());

        var missing = await client.GetAsync($"/api/admin/roles/{Guid.NewGuid()}");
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
