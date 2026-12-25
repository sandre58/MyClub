// -----------------------------------------------------------------------
// <copyright file="HostNonLoopbackBindExitCodeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using FluentAssertions;
using MyClub.PlayUp.Host.Hosting;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Runs the Host as a separate process, because the exit code belongs to the whole process.
/// </summary>
public sealed class HostNonLoopbackBindExitCodeTests
{
    [Fact]
    public async Task Refused_non_loopback_bind_logs_critical_and_exits_with_error_codeAsync()
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory
        };
        startInfo.ArgumentList.Add(typeof(HostListenExposureGuard).Assembly.Location);
        startInfo.ArgumentList.Add("--urls");
        startInfo.ArgumentList.Add("http://0.0.0.0:0");
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        startInfo.Environment["PlayUp__Host__AllowNonLoopbackBind"] = "false";
        startInfo.Environment["Media__StorageRoot"] = Path.Combine(Path.GetTempPath(), "myclub-media-exit-code-tests");

        // The refusal does not depend on a reachable database.
        startInfo.Environment["ConnectionStrings__PlayUp"] =
            "Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused";

        using var process = Process.Start(startInfo)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            var standardOutput = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var standardError = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var output = await standardOutput + await standardError;

            output.Should().Contain("refused to run in a non-Development environment");
            output.Should().Contain("\"@l\":\"Fatal\"");
            process.ExitCode.Should().Be(HostListenExposureGuard.RefusedBindExitCode, output);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }
}
