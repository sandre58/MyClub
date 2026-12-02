// -----------------------------------------------------------------------
// <copyright file="SchematicSpaGoldenFixtureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Application.Tests.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class SchematicSpaGoldenFixtureTests
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 2, 22, 0, 0, TimeSpan.Zero));

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    [Fact]
    public void Schematic_8_4_host_json_fixture_has_resolvable_feed_wires()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 8, 4, thirdPlace: true);
        var schematic = StageSchematicAssembler.Assemble(stage, competition, [stage]);

        schematic.CupShape.Should().NotBeNull();
        schematic.FeedWires.Should().NotBeNullOrEmpty();

        var roundOrders = schematic.Cases
            .Select(c => c.FormPosition.RoundOrder)
            .Where(order => order is not null)
            .Distinct()
            .ToArray();
        roundOrders.Length.Should().BeGreaterThan(1, "multi-round schematic must expose roundOrder on cases");

        var pairKeys = schematic.Connections
            .Select(c => c.PairKey)
            .Where(key => key is not null)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var wire in schematic.FeedWires!)
        {
            pairKeys.Should().Contain(wire.SourcePairKey);
        }

        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var fixturePath = Path.Combine(
            repoRoot,
            "src",
            "PlayUp",
            "web",
            "src",
            "pages",
            "structure",
            "schematic",
            "fixtures",
            "cup-schematic-8-4-draft.host.json");
        File.Exists(fixturePath).Should().BeTrue();
        var fixtureJson = File.ReadAllText(fixturePath);
        fixtureJson.Should().Contain("\"cupShape\"");
        fixtureJson.Should().Contain("\"feedWires\"");
        fixtureJson.Should().Contain("\"pairKey\"");

        var assemblyJson = JsonSerializer.Serialize(schematic, JsonOptions);
        using var fixtureDoc = JsonDocument.Parse(fixtureJson);
        using var assemblyDoc = JsonDocument.Parse(assemblyJson);
        fixtureDoc.RootElement.GetProperty("feedWires").GetArrayLength()
            .Should()
            .Be(assemblyDoc.RootElement.GetProperty("feedWires").GetArrayLength());
    }
}
