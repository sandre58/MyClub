// Fixture: MapGroup must fail the guard.
internal static class FixtureEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/items");
        group.MapGet("/", () => Results.Ok());
    }
}