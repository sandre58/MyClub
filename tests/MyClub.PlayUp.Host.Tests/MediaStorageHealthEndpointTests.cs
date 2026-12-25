// -----------------------------------------------------------------------
// <copyright file="MediaStorageHealthEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class MediaStorageHealthEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task HealthReady_leaves_no_file_in_the_storage_folderAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        await AssertStatusAsync(client, "/health/ready", HttpStatusCode.OK, "Healthy");

        Directory.Exists(factory.MediaStorageRoot).Should().BeTrue("the Host creates it at startup");
        Directory.EnumerateFileSystemEntries(factory.MediaStorageRoot).Should().BeEmpty();
    }

    [IntegrationFact]
    public async Task HealthReady_returns_503_when_the_storage_folder_cannot_be_createdAsync()
    {
        var sink = new CapturingSink();
        await using var factory = CreateFactory(sink);
        await File.WriteAllTextAsync(EnsureParent(factory.MediaStorageRoot), "not a folder");

        try
        {
            using var client = factory.CreateClient();

            await AssertStatusAsync(client, "/health/ready", HttpStatusCode.ServiceUnavailable, "Unhealthy");
            await AssertStatusAsync(client, "/health", HttpStatusCode.OK, "Healthy");

            sink.StorageCause().Should().Be($"Media storage folder is missing: {factory.MediaStorageRoot}");
        }
        finally
        {
            File.Delete(factory.MediaStorageRoot);
        }
    }

    [IntegrationFact]
    public async Task HealthReady_returns_503_and_does_not_recreate_a_removed_storage_folderAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        Directory.Delete(factory.MediaStorageRoot);

        await AssertStatusAsync(client, "/health/ready", HttpStatusCode.ServiceUnavailable, "Unhealthy");

        Directory.Exists(factory.MediaStorageRoot).Should().BeFalse();
    }

    [UnixPermissionsIntegrationFact]
    public async Task HealthReady_returns_503_when_the_storage_folder_is_not_writableAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var sink = new CapturingSink();
        await using var factory = CreateFactory(sink);
        using var client = factory.CreateClient();
        File.SetUnixFileMode(factory.MediaStorageRoot, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        try
        {
            await AssertStatusAsync(client, "/health/ready", HttpStatusCode.ServiceUnavailable, "Unhealthy");

            sink.StorageCause().Should().Be($"Media storage folder is not writable: {factory.MediaStorageRoot}");
        }
        finally
        {
            File.SetUnixFileMode(
                factory.MediaStorageRoot,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static string EnsureParent(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    private static async Task AssertStatusAsync(HttpClient client, string path, HttpStatusCode status, string body)
    {
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        response.StatusCode.Should().Be(status);
        (await response.Content.ReadAsStringAsync()).Should().Be(body);
    }

    private PlayUpWebApplicationFactory CreateFactory(CapturingSink sink) =>
        new(fixture.ConnectionString, configureServices: services => services.AddSingleton<ILogEventSink>(sink));

    private sealed class CapturingSink : ILogEventSink
    {
        private readonly ConcurrentQueue<LogEvent> _events = new();

        public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

        public string? StorageCause() =>
            _events
                .Where(static logEvent => logEvent.Level >= LogEventLevel.Error
                    && Scalar(logEvent, "HealthCheckName") == "media-storage")
                .Select(static logEvent => Scalar(logEvent, "HealthCheckDescription"))
                .Single(static description => description is not null);

        private static string? Scalar(LogEvent logEvent, string property) =>
            (logEvent.Properties.GetValueOrDefault(property) as ScalarValue)?.Value as string;
    }
}
