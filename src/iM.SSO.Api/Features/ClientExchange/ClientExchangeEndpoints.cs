using iM.SSO.Api.Common.Extensions;

namespace iM.SSO.Api.Features.ClientExchange;

public sealed class ClientExchangeEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/clients").WithTags("ClientExchange");
        ExchangeEndpoint.Map(group);
    }
}
