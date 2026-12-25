// -----------------------------------------------------------------------
// <copyright file="ApiRoutePrefixEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed partial class ApiRoutePrefixEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Every_route_but_the_health_probes_is_under_apiAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);

        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText!)
            .ToList();

        routes.Where(route => !route.StartsWith("/api/", StringComparison.Ordinal))
            .Should().BeEquivalentTo("/health", "/health/ready");
    }

    [IntegrationFact]
    public async Task A_path_without_the_prefix_is_not_an_api_routeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/competitions");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [IntegrationFact]
    public async Task Refused_enum_on_a_recorded_event_update_keeps_its_field_codeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var match = $"/api/matches/{Guid.CreateVersion7()}";
        var id = Guid.CreateVersion7();

        (string Url, string Body, string Code)[] cases =
        [
            ($"{match}/recorded-goals/{id}",
                $$"""{"scorerMemberId":"{{id}}","creditedSide":"Unknown"}""",
                ApplicationErrorCodes.InvalidSide),
            ($"{match}/recorded-substitutions/{id}",
                $$"""{"outMemberId":"{{id}}","inMemberId":"{{id}}","side":"Unknown"}""",
                ApplicationErrorCodes.InvalidSide),
            ($"{match}/recorded-disciplinary-events/{id}",
                $$"""{"memberId":"{{id}}","type":"Unknown"}""",
                ApplicationErrorCodes.InvalidDisciplinaryType)
        ];

        foreach (var (url, body, code) in cases)
        {
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await client.PutAsync(new Uri(url, UriKind.Relative), content);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, url);
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            problem.RootElement.GetProperty("code").GetString().Should().Be(code, url);
        }
    }

    // A group prefix applies to routes, not to the Location values written by the endpoints.
    [Fact]
    public void Every_created_location_is_built_on_the_api_prefix()
    {
        var sources = Directory.GetFiles(Path.Combine(LocateHostSourceDirectory(), "Endpoints"), "*.cs")
            .Select(File.ReadAllText)
            .ToList();

        var created = sources.Sum(source => CreatedCallRegex().Count(source));
        var prefixed = sources.Sum(source => PrefixedCreatedCallRegex().Count(source));

        created.Should().BePositive();
        prefixed.Should().Be(created);
    }

    [GeneratedRegex(@"Results\.Created\(", RegexOptions.CultureInvariant)]
    private static partial Regex CreatedCallRegex();

    [GeneratedRegex(@"Results\.Created\(\s*\$""\{ApiRoutes\.Prefix\}/", RegexOptions.CultureInvariant)]
    private static partial Regex PrefixedCreatedCallRegex();

    private static string LocateHostSourceDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "PlayUp", "MyClub.PlayUp.Host");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Host source directory not found.");
    }
}
