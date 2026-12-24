// -----------------------------------------------------------------------
// <copyright file="MediaStorageHealthCheck.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MyClub.PlayUp.Host.Health;

/// <summary>
/// Checks that the Media storage folder exists and accepts new files. It never creates the folder,
/// so a folder removed while the Host runs is reported.
/// </summary>
internal sealed class MediaStorageHealthCheck(string storageRoot) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Check());

    private HealthCheckResult Check()
    {
        if (!Directory.Exists(storageRoot))
        {
            return HealthCheckResult.Unhealthy($"Media storage folder is missing: {storageRoot}");
        }

        try
        {
            // Permissions alone do not tell whether a write succeeds (read-only mount, ACL).
            using var probe = new FileStream(
                Path.Combine(storageRoot, $".readiness-{Guid.NewGuid():N}"),
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 1,
                FileOptions.DeleteOnClose);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return HealthCheckResult.Unhealthy($"Media storage folder is not writable: {storageRoot}", exception);
        }

        return HealthCheckResult.Healthy();
    }
}
