// -----------------------------------------------------------------------
// <copyright file="PathDestinationPersistedShapeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Infrastructure.Persistence.Converters;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence.Converters;

/// <summary>
/// Pins the persisted JSON shape of qualification and progression rules so that refactors of the
/// Domain destination and intent types cannot silently change what is stored.
/// </summary>
public sealed class PathDestinationPersistedShapeTests
{
    private const string ExpectedQualificationRulesJson = """{"Intents":[{"Id":{"Value":"aaaaaaaa-0000-0000-0000-000000000001"},"Order":1,"SourceKind":2,"PositionFrom":1,"PositionTo":2,"DestinationStageId":{"Value":"22222222-2222-2222-2222-222222222222"},"DestinationSlotKeys":["SF1-A","SF2-A"],"DestinationGroupIds":[],"DestinationForm":false},{"Id":{"Value":"aaaaaaaa-0000-0000-0000-000000000002"},"Order":2,"SourceKind":2,"PositionFrom":3,"PositionTo":4,"DestinationStageId":{"Value":"22222222-2222-2222-2222-222222222222"},"DestinationSlotKeys":[],"DestinationGroupIds":[{"Value":"bbbbbbbb-0000-0000-0000-000000000001"}],"DestinationForm":false}],"Paths":[{"Order":1,"Source":{"Scope":1},"Selection":{"Mode":1,"Value":2},"Destination":{"StageId":{"Value":"22222222-2222-2222-2222-222222222222"},"Form":true,"TargetsPopulation":false,"TargetsForm":true,"TargetsSlot":false,"TargetsGroup":false}}]}""";

    private const string ExpectedProgressionRulesJson = """{"Intents":[{"Id":{"Value":"aaaaaaaa-0000-0000-0000-000000000003"},"Order":1,"RoundId":{"Value":"cccccccc-0000-0000-0000-000000000001"},"Outcome":0,"DestinationStageId":{"Value":"22222222-2222-2222-2222-222222222222"},"DestinationSlotKeys":["SF1"],"DestinationGroupIds":[],"DestinationForm":false},{"Id":{"Value":"aaaaaaaa-0000-0000-0000-000000000004"},"Order":2,"RoundId":{"Value":"cccccccc-0000-0000-0000-000000000001"},"Outcome":1,"DestinationStageId":{"Value":"22222222-2222-2222-2222-222222222222"},"DestinationSlotKeys":[],"DestinationGroupIds":[],"DestinationForm":true}],"Paths":[{"SourcePairKey":"SF1","Outcome":0,"Destination":{"StageId":{"Value":"22222222-2222-2222-2222-222222222222"},"SlotKey":"F","Form":false,"TargetsPopulation":false,"TargetsForm":false,"TargetsSlot":true,"TargetsGroup":false}}]}""";

    [Fact]
    public void QualificationRules_persisted_shape_is_stable()
    {
        var stageB = new StageId(Guid.Parse("22222222-2222-2222-2222-222222222222"));
        var intents = new[]
        {
            new QualificationIntent(
                new IntentId(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001")),
                1,
                QualificationIntentSourceKind.Overall,
                1,
                2,
                stageB,
                destinationSlotKeys: ["SF1-A", "SF2-A"]),
            new QualificationIntent(
                new IntentId(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002")),
                2,
                QualificationIntentSourceKind.Overall,
                3,
                4,
                stageB,
                destinationGroupIds: [new GroupId(Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001"))]),
        };
        var paths = new[]
        {
            new QualificationPath(
                1,
                QualificationSource.Overall(),
                new QualificationSelection(SelectionMode.Top, 2),
                PathDestination.ForForm(stageB)),
        };
        var rules = QualificationRules.FromPersisted(intents, paths);

        var json = JsonSerializer.Serialize(rules, StageRegulationJson.Options);

        json.Should().Be(ExpectedQualificationRulesJson);
        var restored = JsonSerializer.Deserialize<QualificationRules>(json, StageRegulationJson.Options);
        restored.Should().Be(rules);
    }

    [Fact]
    public void ProgressionRules_persisted_shape_is_stable()
    {
        var stageB = new StageId(Guid.Parse("22222222-2222-2222-2222-222222222222"));
        var roundId = new RoundId(Guid.Parse("cccccccc-0000-0000-0000-000000000001"));
        var intents = new[]
        {
            new ProgressionIntent(
                new IntentId(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003")),
                1,
                roundId,
                ProgressionOutcome.Winner,
                stageB,
                destinationSlotKeys: ["SF1"]),
            new ProgressionIntent(
                new IntentId(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000004")),
                2,
                roundId,
                ProgressionOutcome.Loser,
                stageB,
                destinationForm: true),
        };
        var paths = new[]
        {
            new ProgressionPath(
                "SF1",
                ProgressionOutcome.Winner,
                PathDestination.ForSlot(stageB, "F")),
        };
        var rules = ProgressionRules.FromPersisted(intents, paths);

        var json = JsonSerializer.Serialize(rules, StageRegulationJson.Options);

        json.Should().Be(ExpectedProgressionRulesJson);
        var restored = JsonSerializer.Deserialize<ProgressionRules>(json, StageRegulationJson.Options);
        restored.Should().Be(rules);
    }

    [Fact]
    public void ProgressionPath_read_with_empty_slot_key_reports_progression_error_code()
    {
        const string json = """
            {"SourcePairKey":"SF1","Outcome":0,"Destination":{"StageId":{"Value":"22222222-2222-2222-2222-222222222222"},"SlotKey":"   ","Form":false}}
            """;

        var act = () => JsonSerializer.Deserialize<ProgressionPath>(json, StageRegulationJson.Options);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionRulesInvalid);
    }
}
