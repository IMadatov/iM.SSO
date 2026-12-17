using iM.SSO.Api.Common.Extensions;

namespace iM.SSO.Api.Features.Admin.Clients;

public sealed class ClientsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/clients").WithTags("AdminClients");
        ListClientsEndpoint.Map(group);
        PaginateClientsEndpoint.Map(group);
        PaginateArchivedClientsEndpoint.Map(group);
        GetClientEndpoint.Map(group);
        GetArchivedClientEndpoint.Map(group);
        CreateClientEndpoint.Map(group);
        UpdateClientEndpoint.Map(group);
        DeleteClientEndpoint.Map(group);
        RepairClientEndpoint.Map(group);
        RotateClientSecretEndpoint.Map(group);
    }
}
