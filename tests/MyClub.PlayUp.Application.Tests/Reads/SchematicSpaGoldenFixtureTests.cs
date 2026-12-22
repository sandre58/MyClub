// -----------------------------------------------------------------------
// <copyright file="SchematicSpaGoldenFixtureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Application.Tests.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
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
    public void Assembled_8_4_draft_matches_host_fixture_feed_wires_and_connections()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 8, 4, true);
        var schematic = StageSchematicAssembler.Assemble(stage, stage.DrawsOf(), competition, [stage], new Dictionary<StageId, StageStandingPenalties>());

        schematic.CupShape.Should().NotBeNull();
        schematic.FeedWires.Should().NotBeNullOrEmpty();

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
        var assemblyJson = JsonSerializer.Serialize(schematic, JsonOptions);

        using var fixtureDoc = JsonDocument.Parse(fixtureJson);
        using var assemblyDoc = JsonDocument.Parse(assemblyJson);

        var fixtureFeed = NormalizeFeedWires(fixtureDoc.RootElement.GetProperty("feedWires"));
        var assemblyFeed = NormalizeFeedWires(assemblyDoc.RootElement.GetProperty("feedWires"));
        fixtureFeed.Should().BeEquivalentTo(assemblyFeed, "SPA golden payload feedWires");

        var fixtureConnections = NormalizeConnections(
            fixtureDoc.RootElement.GetProperty("connections"));
        var assemblyConnections = NormalizeConnections(
            assemblyDoc.RootElement.GetProperty("connections"));
        fixtureConnections.Should().BeEquivalentTo(assemblyConnections, "SPA golden payload connections");
    }

    private static List<string> NormalizeFeedWires(JsonElement array)
    {
        var rows = (from wire in array.EnumerateArray()
                    let source = wire.GetProperty("sourcePairKey").GetString()
                    let target = wire.GetProperty("targetSlotKey").GetString()
                    let outcome = wire.GetProperty("outcome").GetString()
                    select $"{source}|{target}|{outcome}").ToList();

        rows.Sort(StringComparer.Ordinal);
        return rows;
    }

    private static List<string> NormalizeConnections(JsonElement array)
    {
        var rows = new List<string>();
        foreach (var conn in array.EnumerateArray())
        {
            var pairKey = conn.TryGetProperty("pairKey", out var pk) ? pk.GetString() : null;
            var roundOrder = conn.TryGetProperty("roundOrder", out var ro)
                ? ro.GetInt32().ToString(CultureInfo.InvariantCulture)
                : "?";
            var slotA = conn.TryGetProperty("slotAKey", out var a) ? a.GetString() : null;
            var slotB = conn.TryGetProperty("slotBKey", out var b) ? b.GetString() : null;
            rows.Add($"{roundOrder}|{pairKey}|{slotA}|{slotB}");
        }

        rows.Sort(StringComparer.Ordinal);
        return rows;
    }
}
