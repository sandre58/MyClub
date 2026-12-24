// Fixture: two literal routes for a matching guide.
internal static class FixtureEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/items", () => Results.Ok());
        app.MapPost("/items", () => Results.Created("/", null));
    }
}