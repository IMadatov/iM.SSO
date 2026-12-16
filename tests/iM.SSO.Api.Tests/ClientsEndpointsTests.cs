using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Api.Common.Identity;
using iM.SSO.Api.Common.Security;
using iM.SSO.Api.Features.Auth;

namespace iM.SSO.Api.Tests;

public sealed class ClientsEndpointsTests : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;
    private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

    public ClientsEndpointsTests(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Admin_clients_full_lifecycle()
    {
        var client = await CreateAuthedClientAsync();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var clientId = $"hr-portal-{suffix}";

        var create = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId,
            name = "HR Portal",
            redirectUris = new[] { "https://hr.example.gov/callback" },
            requestsPerSecond = 20,
            isEnabled = true,
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var id = createdDoc.RootElement.GetProperty("id").GetString();
        var initialSecret = createdDoc.RootElement.GetProperty("clientSecret").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));
        Assert.False(string.IsNullOrWhiteSpace(initialSecret));
        Assert.StartsWith(ClientSecretGenerator.Prefix, initialSecret);

        var getById = await client.GetAsync($"/api/admin/clients/{id}");
        Assert.Equal(HttpStatusCode.OK, getById.StatusCode);
        using var getDoc = await JsonDocument.ParseAsync(await getById.Content.ReadAsStreamAsync());
        AssertSecretAbsent(getDoc.RootElement);
        Assert.Equal(clientId, getDoc.RootElement.GetProperty("clientId").GetString());

        var list = await client.GetAsync("/api/admin/clients");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using var listDoc = await JsonDocument.ParseAsync(await list.Content.ReadAsStreamAsync());
        foreach (var item in listDoc.RootElement.EnumerateArray())
        {
            AssertSecretAbsent(item);
        }

        Assert.Contains(
            listDoc.RootElement.EnumerateArray(),
            e => e.GetProperty("id").GetString() == id);

        var update = await client.PutAsJsonAsync($"/api/admin/clients/{id}", new
        {
            redirectUris = new[] { "https://hr.example.gov/callback", "https://hr.example.gov/logout" },
            requestsPerSecond = 40,
            isEnabled = false,
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var updatedDoc = await JsonDocument.ParseAsync(await update.Content.ReadAsStreamAsync());
        AssertSecretAbsent(updatedDoc.RootElement);
        Assert.Equal(40, updatedDoc.RootElement.GetProperty("requestsPerSecond").GetInt32());
        Assert.False(updatedDoc.RootElement.GetProperty("isEnabled").GetBoolean());
        var uris = updatedDoc.RootElement.GetProperty("redirectUris").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Equal(2, uris.Length);

        var rotate = await client.PostAsync($"/api/admin/clients/{id}/rotate-secret", null);
        Assert.Equal(HttpStatusCode.OK, rotate.StatusCode);
        using var rotateDoc = await JsonDocument.ParseAsync(await rotate.Content.ReadAsStreamAsync());
        var rotatedSecret = rotateDoc.RootElement.GetProperty("clientSecret").GetString();
        Assert.NotEqual(initialSecret, rotatedSecret);
        Assert.StartsWith(ClientSecretGenerator.Prefix, rotatedSecret);

        var delete = await client.DeleteAsync($"/api/admin/clients/{id}");
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);

        var archivePage = await client.PostAsJsonAsync("/api/admin/clients/pagination/archive", new { rows = 100, first = 0 });
        Assert.Equal(HttpStatusCode.OK, archivePage.StatusCode);
        using var archiveDoc = await JsonDocument.ParseAsync(await archivePage.Content.ReadAsStreamAsync());
        foreach (var item in archiveDoc.RootElement.GetProperty("data").EnumerateArray())
        {
            AssertSecretAbsent(item);
        }

        Assert.Contains(
            archiveDoc.RootElement.GetProperty("data").EnumerateArray(),
            e => e.GetProperty("id").GetString() == id);

        var recreateAfterArchive = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId,
            name = "HR Portal Again",
            redirectUris = new[] { "https://hr.example.gov/callback" },
            requestsPerSecond = 20,
            isEnabled = true,
        });
        Assert.Equal(HttpStatusCode.Conflict, recreateAfterArchive.StatusCode);

        var activeList = await client.GetAsync("/api/admin/clients");
        using var activeDoc = await JsonDocument.ParseAsync(await activeList.Content.ReadAsStreamAsync());
        Assert.DoesNotContain(
            activeDoc.RootElement.EnumerateArray(),
            e => e.GetProperty("id").GetString() == id);

        var repair = await client.GetAsync($"/api/admin/clients/repair/{id}");
        Assert.Equal(HttpStatusCode.OK, repair.StatusCode);

        var getAfterRepair = await client.GetAsync($"/api/admin/clients/{id}");
        Assert.Equal(HttpStatusCode.OK, getAfterRepair.StatusCode);

        var activeListAfterRepair = await client.GetAsync("/api/admin/clients");
        Assert.Equal(HttpStatusCode.OK, activeListAfterRepair.StatusCode);
        using var activeAfterRepairDoc = await JsonDocument.ParseAsync(await activeListAfterRepair.Content.ReadAsStreamAsync());
        Assert.Contains(
            activeAfterRepairDoc.RootElement.EnumerateArray(),
            e => e.GetProperty("id").GetString() == id);
    }

    [Fact]
    public async Task Clients_validation_returns_400_or_409()
    {
        var client = await CreateAuthedClientAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var clientId = $"valid-{suffix}";

        var emptyRedirects = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId = $"empty-uri-{suffix}",
            name = "Bad",
            redirectUris = Array.Empty<string>(),
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.BadRequest, emptyRedirects.StatusCode);

        var fragmentUri = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId = $"frag-{suffix}",
            name = "Bad",
            redirectUris = new[] { "https://example.com/cb#frag" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.BadRequest, fragmentUri.StatusCode);

        var zeroRps = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId = $"rps-{suffix}",
            name = "Bad",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 0,
        });
        Assert.Equal(HttpStatusCode.BadRequest, zeroRps.StatusCode);

        var first = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId,
            name = "First",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var duplicate = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId,
            name = "Duplicate",
            redirectUris = new[] { "https://other.example/callback" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Clients_create_without_token_returns_401()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId = "anon-client",
            name = "Anon",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Moderator_can_create_client()
    {
        var client = await CreateAuthedClientAsync("moderator@example.com");
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var create = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId = $"mod-client-{suffix}",
            name = "Moderator Client",
            redirectUris = new[] { "https://mod.example.gov/callback" },
            requestsPerSecond = 15,
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var secret = doc.RootElement.GetProperty("clientSecret").GetString();
        Assert.False(string.IsNullOrWhiteSpace(secret));
        Assert.StartsWith(ClientSecretGenerator.Prefix, secret);
    }

    [Fact]
    public async Task Permissions_catalog_includes_clients_read_and_manage()
    {
        var client = await CreateAuthedClientAsync();

        var catalog = await client.GetAsync("/api/admin/permissions");
        Assert.Equal(HttpStatusCode.OK, catalog.StatusCode);
        var groups = await catalog.Content.ReadFromJsonAsync<PermissionGroup[]>(_json);
        Assert.NotNull(groups);

        var clientsGroup = Assert.Single(groups, g => g.Resource == "clients");
        Assert.Contains("read", clientsGroup.Actions);
        Assert.Contains("manage", clientsGroup.Actions);
    }

    private static void AssertSecretAbsent(JsonElement element)
    {
        foreach (var prop in element.EnumerateObject())
        {
            Assert.NotEqual("clientSecret", prop.Name, StringComparer.OrdinalIgnoreCase);
        }
    }

    private async Task<HttpClient> CreateAuthedClientAsync(string email = "admin@example.com")
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/sign-in", new
        {
            email,
            password = "Qwerty123$",
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Content.ReadFromJsonAsync<TokenResponse>(_json);
        Assert.NotNull(tokens);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }
}