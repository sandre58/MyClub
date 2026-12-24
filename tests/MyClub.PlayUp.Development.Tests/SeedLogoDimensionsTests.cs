// -----------------------------------------------------------------------
// <copyright file="SeedLogoDimensionsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.Media.Domain;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

public sealed class SeedLogoDimensionsTests
{
    [Fact]
    public void EverySeedLogo_HasReadableAllowedDimensions()
    {
        var logos = Directory.GetFiles(
            Path.Combine(AppContext.BaseDirectory, "Assets", "seed-logos"),
            "*.png",
            SearchOption.AllDirectories);

        logos.Should().NotBeEmpty();
        foreach (var logo in logos)
        {
            MediaImageDimensions
                .TryRead(MediaContentTypes.Png, File.ReadAllBytes(logo), out var width, out var height)
                .Should().BeTrue(logo);
            var act = () => MediaPolicies.EnsureImageDimensionsAllowed(width, height);
            act.Should().NotThrow(logo);
        }
    }
}
