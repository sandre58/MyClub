// -----------------------------------------------------------------------
// <copyright file="HealthEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Npgsql;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-4")]
[Trait("Category", "Integration")]
public sealed class HealthEndpointTests(HostPostgresFixture fixture)
{
    private const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=unreachable;Username=postgres;Password=postgres";

    [IntegrationFact]
    public async Task Health_returns_200_when_databases_are_unreachableAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(UnreachableDatabase);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [IntegrationFact]
    public async Task HealthReady_logs_unreachable_database_once_with_exceptionAsync()
    {
        var sink = new CapturingSink();
        await using var factory = CreateFactory(UnreachableDatabase, sink);

        await AssertNotReadyAsync(factory);

        sink.HealthErrors.Should().HaveCount(2, "each failing check logs one entry");
        DescriptionOf(sink, "playup-database").Should().Be("Database is unreachable.");
        DescriptionOf(sink, "media-database").Should().Be("Database is unreachable.");
        sink.HealthErrors.Should().OnlyContain(static logEvent => logEvent.Exception is NpgsqlException);
    }

    [IntegrationFact]
    public async Task HealthReady_logs_unreachable_database_when_pooled_connections_are_brokenAsync()
    {
        var sink = new CapturingSink();
        const string applicationName = "health-broken-pool";
        var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString)
        {
            ApplicationName = applicationName
        }.ConnectionString;
        await using var factory = CreateFactory(connectionString, sink);
        using (var client = factory.CreateClient())
        {
            using var ready = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));
            ready.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await using (var connection = new NpgsqlConnection(fixture.ConnectionString))
        {
            await connection.OpenAsync();
            await using var terminate = new NpgsqlCommand(
                "SELECT pg_terminate_backend(pid, 5000) FROM pg_stat_activity WHERE application_name = @name",
                connection);
            terminate.Parameters.AddWithValue("name", applicationName);
            await terminate.ExecuteNonQueryAsync();
        }

        await AssertNotReadyAsync(factory);

        sink.Errors.Should().NotBeEmpty();
        sink.Errors.Select(Description).Should().OnlyContain(
            static description => description == "Database is unreachable.");
    }

    [IntegrationFact]
    public async Task HealthReady_logs_pending_migration_names_without_exceptionAsync()
    {
        var sink = new CapturingSink();
        await HostDatabaseMigrationTestHelper.WithPlayUpOneMigrationBehindAsync(
            fixture.ConnectionString,
            async () =>
            {
                await using var factory = CreateFactory(fixture.ConnectionString, sink);
                using var scope = factory.Services.CreateScope();
                var latest = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>()
                    .Database.GetMigrations().Last();

                await AssertNotReadyAsync(factory);

                var entry = sink.Errors.Should().ContainSingle().Subject;
                DescriptionOf(sink, "playup-database").Should().Be($"Database has pending migrations: {latest}.");
                entry.Exception.Should().BeNull();
            });
    }

    [IntegrationFact]
    public async Task HealthReady_returns_503_when_the_database_is_newer_than_the_applicationAsync()
    {
        const string newerMigration = "99990101000000_FromANewerVersion";
        var sink = new CapturingSink();
        await HostDatabaseMigrationTestHelper.WithPlayUpMigrationFromNewerVersionAsync(
            fixture.ConnectionString,
            newerMigration,
            async () =>
            {
                await using var factory = CreateFactory(fixture.ConnectionString, sink);

                await AssertNotReadyAsync(factory);

                DescriptionOf(sink, "playup-database").Should()
                    .Be($"Database has migrations unknown to this application: {newerMigration}.");
            });
    }

    [IntegrationFact]
    public async Task HealthReady_logs_unreadable_migration_state_with_exceptionAsync()
    {
        var role = $"health_no_history_{Guid.NewGuid():N}";
        await using var admin = NpgsqlDataSource.Create(fixture.ConnectionString);
        await using (var create = admin.CreateCommand($"CREATE ROLE {role} LOGIN PASSWORD '{role}'"))
        {
            await create.ExecuteNonQueryAsync();
        }

        try
        {
            var sink = new CapturingSink();
            var connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString)
            {
                Username = role,
                Password = role,
                Pooling = false
            }.ConnectionString;
            await using var factory = CreateFactory(connectionString, sink);

            await AssertNotReadyAsync(factory);

            DescriptionOf(sink, "playup-database").Should().Be("Database migration state could not be read.");
            sink.HealthEntry("playup-database").Exception.Should().BeOfType<PostgresException>();
        }
        finally
        {
            await using var drop = admin.CreateCommand($"DROP ROLE {role}");
            await drop.ExecuteNonQueryAsync();
        }
    }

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
    public async Task HealthReady_returns_503_when_playup_migrations_are_pendingAsync() =>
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

    [IntegrationFact]
    public async Task HealthReady_returns_503_when_media_migrations_are_pendingAsync() =>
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

    private static PlayUpWebApplicationFactory CreateFactory(string connectionString, CapturingSink sink) =>
        new(connectionString, configureServices: services => services.AddSingleton<ILogEventSink>(sink));

    private static async Task AssertNotReadyAsync(PlayUpWebApplicationFactory factory)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(new Uri("/health/ready", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Be("Unhealthy");
    }

    private static string? DescriptionOf(CapturingSink sink, string checkName) =>
        Description(sink.HealthEntry(checkName));

    private static string? Description(LogEvent logEvent) => Scalar(logEvent, "HealthCheckDescription");

    private static string? Scalar(LogEvent logEvent, string property) =>
        (logEvent.Properties.GetValueOrDefault(property) as ScalarValue)?.Value as string;

    private sealed class CapturingSink : ILogEventSink
    {
        private readonly ConcurrentQueue<LogEvent> _events = new();

        public IReadOnlyList<LogEvent> Errors =>
            [.. _events.Where(static logEvent => logEvent.Level >= LogEventLevel.Error)];

        public IReadOnlyList<LogEvent> HealthErrors =>
            [.. Errors.Where(static logEvent => Scalar(logEvent, "HealthCheckName") is not null)];

        public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

        public LogEvent HealthEntry(string checkName) =>
            Errors.Single(logEvent =>
                Description(logEvent) is not null && Scalar(logEvent, "HealthCheckName") == checkName);
    }
}
