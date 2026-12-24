// -----------------------------------------------------------------------
// <copyright file="HealthEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text;
using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres")]
[Trait("Category", "Integration")]
public sealed class HealthEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Health_returns_200_when_database_is_availableAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Be("Healthy");
    }

    [IntegrationFact]
    public async Task HealthReady_returns_200_when_databases_are_migratedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Be("Healthy");
    }

    [IntegrationFact]
    public async Task HealthReady_returns_503_when_playup_migrations_are_pendingAsync()
    {
        await HostDatabaseMigrationTestHelper.WithPlayUpOneMigrationBehindAsync(
            fixture.ConnectionString,
            async () =>
            {
                await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
                using var client = factory.CreateClient();

                using var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

                response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
                (await response.Content.ReadAsStringAsync()).Should().Be("Unhealthy");
            }).ConfigureAwait(false);
    }

    [IntegrationFact]
    public async Task HealthReady_returns_503_when_media_migrations_are_pendingAsync()
    {
        await HostDatabaseMigrationTestHelper.WithMediaSchemaUnmigratedAsync(
            fixture.ConnectionString,
            async () =>
            {
                await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
                using var client = factory.CreateClient();

                using var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

                response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
                (await response.Content.ReadAsStringAsync()).Should().Be("Unhealthy");
            }).ConfigureAwait(false);
    }

    [IntegrationFact]
    public async Task HealthReady_returns_503_when_media_database_is_unreachableAsync()
    {
        const string unreachableMedia =
            "Host=127.0.0.1;Port=1;Database=unreachable;Username=postgres;Password=postgres";
        await using var customFactory = new PlayUpWebApplicationFactory(
            fixture.ConnectionString,
            mediaConnectionString: unreachableMedia);
        using var client = customFactory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Be("Unhealthy");
    }

    [IntegrationFact]
    public async Task HealthReady_does_not_expose_internal_details_when_unhealthyAsync()
    {
        await using var customFactory = new PlayUpWebApplicationFactory(
            fixture.ConnectionString,
            mediaConnectionString:
            "Host=127.0.0.1;Port=1;Database=unreachable;Username=x;Password=y");
        using var client = customFactory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Be("Unhealthy");
        Encoding.UTF8.GetByteCount(body).Should().BeLessThan(64);
    }
}
