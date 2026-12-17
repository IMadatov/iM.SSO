using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using iM.SSO.Shared.Auth;
using iM.SSO.Api.Features.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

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

        var create = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "HR Portal",
            redirectUris = new[] { "https://hr.example.gov/callback" },
            requestsPerSecond = 20,
            isEnabled = true,
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var id = createdDoc.RootElement.GetProperty("id").GetString();
        var generatedClientId = createdDoc.RootElement.GetProperty("clientId").GetString();
        var initialSecret = createdDoc.RootElement.GetProperty("clientSecret").GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));
        Assert.StartsWith("imssocid-hr-portal-", generatedClientId);
        Assert.Matches("^imssocid-hr-portal-[A-Za-z0-9_-]+$", generatedClientId);
        Assert.StartsWith(ClientSecretGenerator.Prefix, initialSecret);

        var getById = await client.GetAsync($"/api/admin/clients/{id}");
        Assert.Equal(HttpStatusCode.OK, getById.StatusCode);
        using var getDoc = await JsonDocument.ParseAsync(await getById.Content.ReadAsStreamAsync());
        AssertSecretAbsent(getDoc.RootElement);
        Assert.Equal(generatedClientId, getDoc.RootElement.GetProperty("clientId").GetString());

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
        Assert.Equal(generatedClientId, rotateDoc.RootElement.GetProperty("clientId").GetString());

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

        var createAfterArchive = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "HR Portal Again",
            redirectUris = new[] { "https://hr.example.gov/callback" },
            requestsPerSecond = 20,
            isEnabled = true,
        });
        Assert.Equal(HttpStatusCode.OK, createAfterArchive.StatusCode);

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
    public async Task Clients_validation_returns_400()
    {
        var client = await CreateAuthedClientAsync();

        var emptyRedirects = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "Bad",
            redirectUris = Array.Empty<string>(),
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.BadRequest, emptyRedirects.StatusCode);
        using var emptyDoc = await JsonDocument.ParseAsync(await emptyRedirects.Content.ReadAsStreamAsync());
        Assert.Equal("At least one redirect URI is required.", emptyDoc.RootElement.GetProperty("error").GetString());

        var fragmentUri = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "Bad",
            redirectUris = new[] { "https://example.com/cb#frag" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.BadRequest, fragmentUri.StatusCode);
        using var fragmentDoc = await JsonDocument.ParseAsync(await fragmentUri.Content.ReadAsStreamAsync());
        Assert.Equal(
            "Redirect URI must not contain a fragment: https://example.com/cb#frag",
            fragmentDoc.RootElement.GetProperty("error").GetString());

        var zeroRps = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "Bad",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 0,
        });
        Assert.Equal(HttpStatusCode.BadRequest, zeroRps.StatusCode);
        using var rpsDoc = await JsonDocument.ParseAsync(await zeroRps.Content.ReadAsStreamAsync());
        Assert.Equal("Requests per second must be at least 1.", rpsDoc.RootElement.GetProperty("error").GetString());

        var first = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "First",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var firstDoc = await JsonDocument.ParseAsync(await first.Content.ReadAsStreamAsync());
        var firstId = firstDoc.RootElement.GetProperty("clientId").GetString();

        var second = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "Second",
            redirectUris = new[] { "https://other.example/callback" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using var secondDoc = await JsonDocument.ParseAsync(await second.Content.ReadAsStreamAsync());
        var secondId = secondDoc.RootElement.GetProperty("clientId").GetString();
        Assert.StartsWith(ClientIdGenerator.Prefix, firstId);
        Assert.StartsWith(ClientIdGenerator.Prefix, secondId);
        Assert.NotEqual(firstId, secondId);
    }

    [Fact]
    public async Task Clients_contract_errors_and_missing_ids()
    {
        var client = await CreateAuthedClientAsync();

        var blankName = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "  ",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.BadRequest, blankName.StatusCode);
        using var blankDoc = await JsonDocument.ParseAsync(await blankName.Content.ReadAsStreamAsync());
        Assert.Equal("Name is required.", blankDoc.RootElement.GetProperty("error").GetString());

        var emptyRedirects = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "Bad",
            redirectUris = Array.Empty<string>(),
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.BadRequest, emptyRedirects.StatusCode);
        using var emptyDoc = await JsonDocument.ParseAsync(await emptyRedirects.Content.ReadAsStreamAsync());
        Assert.Equal("At least one redirect URI is required.", emptyDoc.RootElement.GetProperty("error").GetString());

        var zeroRps = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "Bad",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 0,
        });
        Assert.Equal(HttpStatusCode.BadRequest, zeroRps.StatusCode);
        using var rpsDoc = await JsonDocument.ParseAsync(await zeroRps.Content.ReadAsStreamAsync());
        Assert.Equal("Requests per second must be at least 1.", rpsDoc.RootElement.GetProperty("error").GetString());

        var missingId = Guid.NewGuid();
        var missingGet = await client.GetAsync($"/api/admin/clients/{missingId}");
        Assert.Equal(HttpStatusCode.NotFound, missingGet.StatusCode);

        var missingUpdate = await client.PutAsJsonAsync($"/api/admin/clients/{missingId}", new { name = "Nope" });
        Assert.Equal(HttpStatusCode.NotFound, missingUpdate.StatusCode);

        var missingRotate = await client.PostAsync($"/api/admin/clients/{missingId}/rotate-secret", null);
        Assert.Equal(HttpStatusCode.NotFound, missingRotate.StatusCode);
    }

    [Fact]
    public async Task Create_ignores_caller_supplied_client_id()
    {
        var client = await CreateAuthedClientAsync();
        var create = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            clientId = "caller-chosen-id",
            name = "Ignored Id",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var clientId = doc.RootElement.GetProperty("clientId").GetString();
        Assert.NotEqual("caller-chosen-id", clientId);
        Assert.StartsWith("imssocid-ignored-id-", clientId);
    }

    [Fact]
    public async Task Update_does_not_change_client_id()
    {
        var client = await CreateAuthedClientAsync();
        var create = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "Frozen Id",
            redirectUris = new[] { "https://example.com/callback" },
            requestsPerSecond = 10,
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createdDoc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var id = createdDoc.RootElement.GetProperty("id").GetString();
        var originalClientId = createdDoc.RootElement.GetProperty("clientId").GetString();

        var update = await client.PutAsJsonAsync($"/api/admin/clients/{id}", new
        {
            clientId = "mutated-id",
            name = "Frozen Id Updated",
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using var updatedDoc = await JsonDocument.ParseAsync(await update.Content.ReadAsStreamAsync());
        Assert.Equal(originalClientId, updatedDoc.RootElement.GetProperty("clientId").GetString());
        Assert.Equal("Frozen Id Updated", updatedDoc.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Legacy_client_id_still_lists_rotates_archives_and_repairs()
    {
        var legacyId = Guid.NewGuid();
        const string legacyClientId = "hr-portal-legacy";
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<ApplicationClient>>();
            var now = DateTimeOffset.UtcNow;
            var entity = new ApplicationClient
            {
                Id = legacyId,
                ClientId = legacyClientId,
                Name = "Legacy HR",
                RedirectUris = ["https://hr.example.gov/callback"],
                RequestsPerSecond = 10,
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now,
            };
            entity.ClientSecretHash = hasher.HashPassword(entity, "legacy-secret");
            db.ApplicationClients.Add(entity);
            await db.SaveChangesAsync();
        }

        var client = await CreateAuthedClientAsync();
        var get = await client.GetAsync($"/api/admin/clients/{legacyId}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        using var getDoc = await JsonDocument.ParseAsync(await get.Content.ReadAsStreamAsync());
        Assert.Equal(legacyClientId, getDoc.RootElement.GetProperty("clientId").GetString());

        var rotate = await client.PostAsync($"/api/admin/clients/{legacyId}/rotate-secret", null);
        Assert.Equal(HttpStatusCode.OK, rotate.StatusCode);
        using var rotateDoc = await JsonDocument.ParseAsync(await rotate.Content.ReadAsStreamAsync());
        Assert.Equal(legacyClientId, rotateDoc.RootElement.GetProperty("clientId").GetString());
        Assert.StartsWith(ClientSecretGenerator.Prefix, rotateDoc.RootElement.GetProperty("clientSecret").GetString());

        var delete = await client.DeleteAsync($"/api/admin/clients/{legacyId}");
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);

        var repair = await client.GetAsync($"/api/admin/clients/repair/{legacyId}");
        Assert.Equal(HttpStatusCode.OK, repair.StatusCode);

        var getAfterRepair = await client.GetAsync($"/api/admin/clients/{legacyId}");
        Assert.Equal(HttpStatusCode.OK, getAfterRepair.StatusCode);
    }

    [Fact]
    public async Task Clients_create_without_token_returns_401()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/admin/clients", new
        {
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

        var create = await client.PostAsJsonAsync("/api/admin/clients", new
        {
            name = "Moderator Client",
            redirectUris = new[] { "https://mod.example.gov/callback" },
            requestsPerSecond = 15,
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await create.Content.ReadAsStreamAsync());
        var secret = doc.RootElement.GetProperty("clientSecret").GetString();
        var clientId = doc.RootElement.GetProperty("clientId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(secret));
        Assert.StartsWith(ClientSecretGenerator.Prefix, secret);
        Assert.StartsWith(ClientIdGenerator.Prefix, clientId);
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