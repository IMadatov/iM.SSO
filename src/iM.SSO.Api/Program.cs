using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Common.Persistence;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "iM.SSO";
        document.Info.Version = "v1";
        document.Info.Description = "Department Single Sign-On API";
        return Task.CompletedTask;
    });
});
builder.AddNpgsqlDbContext<AppDbContext>("sso-db");

var app = builder.Build();

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("iM.SSO");
        options.ProxyUrl = null;
    });
}

app.UseHttpsRedirection();
app.MapEndpointGroups();

app.Run();

public partial class Program;
