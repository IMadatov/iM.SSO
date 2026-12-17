using iM.SSO.Infrastructure.Persistence;

namespace iM.SSO.Api.Tests;

public sealed class AssemblySmokeTests
{
    [Fact]
    public void Infrastructure_assembly_loads_and_exposes_AppDbContext()
    {
        var type = typeof(AppDbContext);

        Assert.Equal("iM.SSO.Infrastructure", type.Assembly.GetName().Name);
        Assert.Equal("AppDbContext", type.Name);
    }
}
