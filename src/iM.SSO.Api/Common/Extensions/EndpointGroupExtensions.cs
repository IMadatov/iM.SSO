using System.Reflection;

namespace iM.SSO.Api.Common.Extensions;

public static class EndpointGroupExtensions
{
    public static IEndpointRouteBuilder MapEndpointGroups(this IEndpointRouteBuilder app, Assembly? assembly = null)
    {
        assembly ??= Assembly.GetExecutingAssembly();

        var groups = assembly
            .GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                        && typeof(IEndpointGroup).IsAssignableFrom(t));

        foreach (var type in groups)
        {
            var group = (IEndpointGroup)Activator.CreateInstance(type)!;
            group.Map(app);
        }

        return app;
    }
}
