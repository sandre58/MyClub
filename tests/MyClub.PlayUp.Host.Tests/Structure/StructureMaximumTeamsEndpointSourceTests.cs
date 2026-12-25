// -----------------------------------------------------------------------
// <copyright file="StructureMaximumTeamsEndpointSourceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class StructureMaximumTeamsEndpointSourceTests
{
    [Fact]
    public void Structure_mutating_endpoints_do_not_load_structure_view_for_team_limit()
    {
        var hostDir = LocateHostSourceDirectory();
        var helpers = File.ReadAllText(Path.Combine(hostDir, "Endpoints", "EndpointHttpHelpers.cs"));
        var structureEndpoints = File.ReadAllText(Path.Combine(hostDir, "Endpoints", "StructureEndpoints.cs"));

        helpers.Should().NotContain(
            "GetCompetitionMaximumTeamsAsync",
            "team cap must not use a structure-view prefetch helper");
        helpers.Should().NotContain(
            "GetStructureViewAsync",
            "configure must resolve maximum teams under the competition lock instead");
        structureEndpoints.Should().NotContain(
            "GetCompetitionMaximumTeamsAsync",
            "add/insert stage must pass a locked buildIntent to the executor");
    }

    private static string LocateHostSourceDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "PlayUp", "MyClub.PlayUp.Host");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Host source directory not found.");
    }
}
