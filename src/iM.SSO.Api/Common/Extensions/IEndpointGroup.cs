namespace iM.SSO.Api.Common.Extensions;

/// <summary>
/// Marker for vertical-slice endpoint groups discovered and mapped at startup.
/// </summary>
public interface IEndpointGroup
{
    void Map(IEndpointRouteBuilder app);
}
