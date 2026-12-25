// -----------------------------------------------------------------------
// <copyright file="IntegrationFactAttribute.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.IO.Pipes;
using Xunit;

namespace MyClub.TestSupport;

public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute() => Skip = IntegrationTestGate.SkipReason();
}

public sealed class IntegrationTheoryAttribute : TheoryAttribute
{
    public IntegrationTheoryAttribute() => Skip = IntegrationTestGate.SkipReason();
}

/// <summary>
/// Decides whether PostgreSQL integration tests run. Locally they are skipped without Docker and without a server in
/// <see cref="TestPostgres.ServerVariable"/>; on CI (<c>CI=true</c>) they always run, so a missing Docker fails the
/// build instead of passing silently.
/// </summary>
internal static class IntegrationTestGate
{
    private static readonly Lazy<bool> DockerAvailable = new(IsDockerAvailable);

    internal static string? SkipReason() =>
        TestPostgres.ServerConnectionString is not null || IsContinuousIntegration() || DockerAvailable.Value
            ? null
            : $"PostgreSQL integration tests require Docker or {TestPostgres.ServerVariable}.";

    private static bool IsContinuousIntegration() =>
        string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);

    private static bool IsDockerAvailable()
    {
        if (!OperatingSystem.IsWindows())
        {
            return File.Exists("/var/run/docker.sock");
        }

        try
        {
            using var client =
                new NamedPipeClientStream(".", "docker_engine", PipeDirection.InOut, PipeOptions.Asynchronous);
            client.Connect(2000);
            return client.IsConnected;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
