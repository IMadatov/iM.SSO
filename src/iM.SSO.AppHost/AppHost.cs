using iM.SSO.AppHost;

NodePath.EnsureOnPath();

var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithPgAdmin()
    .AddDatabase("sso-db");

var redis = builder.AddRedis("redis");

// Pin http to launchSettings port so the Angular `apiUrl` (localhost:5241) stays valid under Aspire.
var api = builder.AddDotnetProject("api", "../iM.SSO.Api/iM.SSO.Api.csproj")
    .WithReference(postgres)
    .WaitFor(postgres)
    .WithReference(redis)
    .WaitFor(redis)
    .WithHttpEndpoint(port: 5241, name: "http")
    .WithExternalHttpEndpoints();

const string webDir = "../iM.SSO.Web";

// Orval client generation (OpenAPI export → Angular services).
// - Automatic: npm `prestart` runs `api:generate` when Aspire starts `web` (after npm install).
// - Manual: start this resource from the Aspire dashboard to regenerate without restarting web.
builder.AddExecutable("api-generate", "npm", webDir, "run", "api:generate")
    .WithExplicitStart();

builder.AddJavaScriptApp("web", webDir, runScriptName: "start")
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints()
    .WithReference(api)
    .WaitFor(api);

builder.Build().Run();
