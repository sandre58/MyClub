// -----------------------------------------------------------------------
// <copyright file="IntegrationFactAttribute.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.IO.Pipes;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute() => Skip = IntegrationTestGate.SkipReason();
}

internal static class IntegrationTestGate
{
    internal static string? SkipReason() => IsContinuousIntegration() || CheckDockerSocket() ? null : "Docker is required for PostgreSQL integration tests.";

    private static bool IsContinuousIntegration() =>
        string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);

    internal static bool CheckDockerSocket()
    {
        if (!OperatingSystem.IsWindows())
        {
            return File.Exists("/var/run/docker.sock");
        }

        try
        {
            using var client =
                new NamedPipeClientStream(".", "docker_engine", PipeDirection.InOut, PipeOptions.Asynchronous);
            client.Connect(200);
            return client.IsConnected;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
