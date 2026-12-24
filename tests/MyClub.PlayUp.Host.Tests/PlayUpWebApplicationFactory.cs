// -----------------------------------------------------------------------
// <copyright file="PlayUpWebApplicationFactory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MyClub.PlayUp.Host.Tests;

internal sealed class PlayUpWebApplicationFactory(
    string connectionString,
    string environment = "Development",
    Action<IServiceCollection>? configureServices = null,
    string? competitionLockTimeout = null,
    string? mediaConnectionString = null)
    : WebApplicationFactory<Program>
{
    private readonly string _mediaStorageRoot = Path.Combine(
        Path.GetTempPath(),
        "myclub-media-host-tests",
        Guid.NewGuid().ToString("N"));

    internal string MediaStorageRoot => _mediaStorageRoot;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseSetting("ConnectionStrings:PlayUp", connectionString);
        builder.UseSetting("ConnectionStrings:Media", mediaConnectionString ?? connectionString);
        builder.UseSetting("Media:StorageRoot", _mediaStorageRoot);
        builder.UseSetting(
            "PlayUp:CompetitionLockTimeout",
            competitionLockTimeout ?? "00:00:20");
        builder.UseEnvironment(environment);

        if (configureServices is not null)
        {
            builder.ConfigureTestServices(configureServices);
        }
    }
}
