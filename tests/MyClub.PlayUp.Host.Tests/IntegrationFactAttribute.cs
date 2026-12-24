// -----------------------------------------------------------------------
// <copyright file="IntegrationFactAttribute.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.IO.Pipes;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        Skip = SkipReason();
    }

    internal static string? SkipReason()
    {
        // On CI the tests must run (and fail loudly if Docker is missing), never report a silent skip.
        if (!IsDockerAvailable() && !IsContinuousIntegration())
        {
            return "Docker is required for PostgreSQL integration tests.";
        }

        return null;
    }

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
            using var client = new NamedPipeClientStream(".", "docker_engine", PipeDirection.InOut, PipeOptions.Asynchronous);
            client.Connect(2000);
            return client.IsConnected;
        }
        catch (Exception)
        {
            return false;
        }
    }
}

public sealed class IntegrationTheoryAttribute : TheoryAttribute
{
    public IntegrationTheoryAttribute()
    {
        Skip = IntegrationFactAttribute.SkipReason();
    }
}
