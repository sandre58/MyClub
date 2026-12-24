// Fixture: non-literal path must fail the guard.
internal static class FixtureEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var path = "/items";
        app.MapGet(path, () => Results.Ok());
    }
}