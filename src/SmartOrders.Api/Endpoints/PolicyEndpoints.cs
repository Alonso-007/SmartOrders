using SmartOrders.Application.Abstractions;

namespace SmartOrders.Api.Endpoints;

public static class PolicyEndpoints
{
    public static IEndpointRouteBuilder MapPolicyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/policies", (IPolicyCatalog catalog) => TypedResults.Ok(catalog.List()));

        return app;
    }
}
