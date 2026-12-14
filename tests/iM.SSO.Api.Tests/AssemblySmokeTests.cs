using iM.SSO.Api.Common.Persistence;

namespace iM.SSO.Api.Tests;

public sealed class AssemblySmokeTests
{
    [Fact]
    public void Api_assembly_loads_and_exposes_AppDbContext()
    {
        var type = typeof(AppDbContext);

        Assert.Equal("iM.SSO.Api", type.Assembly.GetName().Name);
        Assert.Equal("AppDbContext", type.Name);
    }
}
