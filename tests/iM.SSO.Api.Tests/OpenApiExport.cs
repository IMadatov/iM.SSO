using System.Text.Json;
using System.Text.Json.Nodes;

namespace iM.SSO.Api.Tests;

/// <summary>
/// Writes the ASP.NET OpenAPI document for Orval. Run:
/// <c>dotnet test --filter ExportOpenApi_writes_document_for_orval</c>
/// </summary>
public sealed class OpenApiExport : IClassFixture<AuthWebApplicationFactory>
{
    private readonly AuthWebApplicationFactory _factory;

    public OpenApiExport(AuthWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task ExportOpenApi_writes_document_for_orval()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");
        Assert.True(response.IsSuccessStatusCode, $"OpenAPI fetch failed: {(int)response.StatusCode}");

        var json = await response.Content.ReadAsStringAsync();
        var node = JsonNode.Parse(json)
                   ?? throw new InvalidOperationException("OpenAPI document was empty.");

        // Prefer absolute paths under the API host; Orval mutator prepends DITokens.API_BASE_URL origin.
        node["servers"] = new JsonArray(new JsonObject { ["url"] = "/" });

        var webRoot = FindWebRoot();
        var outDir = Path.Combine(webRoot, "openapi");
        Directory.CreateDirectory(outDir);
        var outPath = Path.Combine(outDir, "openapi.json");

        await File.WriteAllTextAsync(
            outPath,
            node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        Assert.True(File.Exists(outPath));
    }

    private static string FindWebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "iM.SSO.Web");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate src/iM.SSO.Web from test output.");
    }
}
