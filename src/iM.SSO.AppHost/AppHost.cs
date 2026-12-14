using iM.SSO.AppHost;

NodePath.EnsureOnPath();

var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithPgAdmin()
    .AddDatabase("sso-db");

builder.AddDotnetProject("api", "../iM.SSO.Api/iM.SSO.Api.csproj")
    .WithReference(postgres)
    .WaitFor(postgres)
    .WithExternalHttpEndpoints();

builder.AddJavaScriptApp("web", "../iM.SSO.Web", runScriptName: "start")
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints();

builder.Build().Run();
