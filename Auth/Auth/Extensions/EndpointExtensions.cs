using Auth.Endpoints;
using Auth.Endpoints.Admin;

namespace Auth.Extensions;

public static class EndpointExtensions
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        RegisterEndpoint.Map(app);
        LoginEndpoint.Map(app);
        RefreshTokenEndpoint.Map(app);
        GoogleLoginEndpoint.Map(app);

        GetAuditEndpoint.Map(app);
        NewCustomersEndpoint.Map(app);
    }
}