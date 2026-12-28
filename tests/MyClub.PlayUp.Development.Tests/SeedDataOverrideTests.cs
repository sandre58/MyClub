// -----------------------------------------------------------------------
// <copyright file="SeedDataOverrideTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Text.Json;
using FluentAssertions;
using MyClub.PlayUp.Development.Datasets;
using MyClub.PlayUp.Development.Generators;
using MyClub.PlayUp.Development.Runtime;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

public sealed class SeedDataOverrideTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"seed-data-{Guid.CreateVersion7():N}");

    public SeedDataOverrideTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Dataset_override_replaces_the_matching_key_and_keeps_the_other_datasets()
    {
        var datasets = Path.Combine(_root, "datasets");
        Directory.CreateDirectory(datasets);
        var local = new
        {
            key = "ligue-1",
            displayName = "Local League",
            shortName = "LL",
            teams = new[] { new { displayName = "Local Club", shortName = "LCL" } },
        };
        File.WriteAllText(Path.Combine(datasets, "ligue-1.json"), JsonSerializer.Serialize(local));

        var catalog = DatasetCatalog.LoadFromAssembly(typeof(DatasetCatalog).Assembly, _root);

        catalog.Get("ligue-1").DisplayName.Should().Be("Local League");
        catalog.GetTeams("ligue-1").Select(team => team.DisplayName).Should().Equal("Local Club");
        catalog.Get("champions-league").Teams.Should().HaveCount(32);
    }

    [Fact]
    public void Squad_override_replaces_the_embedded_catalog_when_the_file_is_present()
    {
        var players = Enumerable.Range(1, 11).ToDictionary(
            number => number.ToString(CultureInfo.InvariantCulture),
            number => $"Local Player {number}");
        var squads = new Dictionary<string, object>
        {
            ["Local Club"] = new { staff = new[] { "Local Coach" }, players },
        };
        File.WriteAllText(Path.Combine(_root, "squads.json"), JsonSerializer.Serialize(squads));

        var catalog = SquadCatalog.LoadFromAssembly(typeof(SquadCatalog).Assembly, _root);

        catalog.TryGet("Local Club", out var members).Should().BeTrue();
        members.Should().Contain(member => member.DisplayName == "Local Coach");
        var embeddedTeam = DatasetCatalog.LoadFromAssembly(typeof(DatasetCatalog).Assembly)
            .GetTeams("ligue-1")[0].DisplayName;
        catalog.TryGet(embeddedTeam, out _).Should().BeFalse();
    }

    [Fact]
    public void Squad_catalog_without_override_file_uses_the_embedded_overlay()
    {
        var embeddedTeam = DatasetCatalog.LoadFromAssembly(typeof(DatasetCatalog).Assembly)
            .GetTeams("ligue-1")[0].DisplayName;

        var catalog = SquadCatalog.LoadFromAssembly(typeof(SquadCatalog).Assembly, _root);

        catalog.TryGet(embeddedTeam, out _).Should().BeTrue();
    }

    [Fact]
    public void TryResolveFile_returns_files_under_the_root_only()
    {
        var logos = Path.Combine(_root, "logos");
        Directory.CreateDirectory(Path.Combine(logos, "teams"));
        File.WriteAllBytes(Path.Combine(logos, "teams", "crest.png"), [0x89]);
        File.WriteAllBytes(Path.Combine(_root, "outside.png"), [0x89]);

        SeedDataDirectory.TryResolveFile(logos, "teams/crest.png").Should().Be(Path.GetFullPath(Path.Combine(logos, "teams", "crest.png")));
        SeedDataDirectory.TryResolveFile(logos, "teams/missing.png").Should().BeNull();
        SeedDataDirectory.TryResolveFile(logos, "../outside.png").Should().BeNull();
    }
}
