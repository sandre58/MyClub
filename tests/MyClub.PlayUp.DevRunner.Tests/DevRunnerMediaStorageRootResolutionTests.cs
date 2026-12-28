// -----------------------------------------------------------------------
// <copyright file="DevRunnerMediaStorageRootResolutionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MyClub.PlayUp.DevRunner.Tests;

public sealed class DevRunnerMediaStorageRootResolutionTests
{
    [Fact]
    public void Relative_storage_root_matches_host_content_root_resolution()
    {
        var hostContentRoot = DevRunnerMediaStorageRoot.HostContentRootPath();
        var expected = Path.GetFullPath(Path.Combine(hostContentRoot, ".local", "media"));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Media:StorageRoot"] = ".local/media" })
            .Build();

        DevRunnerMediaStorageRoot.Resolve(configuration).Should().Be(expected);
    }

    [Fact]
    public void Default_configuration_points_at_host_local_media()
    {
        var hostContentRoot = DevRunnerMediaStorageRoot.HostContentRootPath();
        var expected = Path.GetFullPath(Path.Combine(hostContentRoot, ".local", "media"));

        var configuration = new ConfigurationBuilder().Build();

        DevRunnerMediaStorageRoot.Resolve(configuration).Should().Be(expected);
    }
}
