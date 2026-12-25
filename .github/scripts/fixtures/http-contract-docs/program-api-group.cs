// Fixture: endpoint routes mapped under the API group, health probe at the root.
var api = app.MapGroup(ApiRoutes.Prefix);
api.MapFixtureEndpoints();
app.MapHealthChecks(
    "/health",
    new HealthCheckOptions());
