// -----------------------------------------------------------------------
// <copyright file="MediaStorageRootGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using MyClub.PlayUp.Host.Hosting;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class MediaStorageRootGuardTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".local/media")]
    [InlineData("media")]
    public void Production_refuses_a_media_folder_that_is_not_a_full_path(string? storageRoot)
    {
        var check = () => Check("Production", storageRoot);

        check.Should().Throw<InvalidOperationException>().WithMessage("*Media:StorageRoot*full path*");
    }

    [Fact]
    public void Production_accepts_a_full_path()
    {
        var check = () => Check("Production", Path.Combine(Path.GetTempPath(), "media"));

        check.Should().NotThrow();
    }

    [Fact]
    public void Development_accepts_a_relative_path()
    {
        var check = () => Check("Development", ".local/media");

        check.Should().NotThrow();
    }

    private static void Check(string environment, string? storageRoot) =>
        MediaStorageRootGuard.Check(
            new HostingEnvironment { EnvironmentName = environment },
            new ConfigurationBuilder()
                .AddInMemoryCollection([new(MediaStorageRootGuard.StorageRootConfigKey, storageRoot)])
                .Build());
}
