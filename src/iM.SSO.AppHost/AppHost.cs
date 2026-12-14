var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithPgAdmin()
    .AddDatabase("sso-db");

builder.AddDotnetProject("api", "../iM.SSO.Api/iM.SSO.Api.csproj")
    .WithReference(postgres)
    .WaitFor(postgres)
    .WithExternalHttpEndpoints();

builder.Build().Run();
