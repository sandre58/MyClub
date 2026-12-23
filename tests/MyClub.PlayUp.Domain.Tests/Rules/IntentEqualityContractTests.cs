// -----------------------------------------------------------------------
// <copyright file="IntentEqualityContractTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Rules;

/// <summary>
/// Guards manual <see cref="object.Equals(object?)"/> / <see cref="object.GetHashCode"/> on intent types:
/// every stored property must affect equality; adding a property without updating equality must fail here.
/// </summary>
public sealed class IntentEqualityContractTests
{
    private static readonly string[] QualificationComputedPropertyNames =
    [
        nameof(QualificationIntent.TargetsPopulation),
        nameof(QualificationIntent.TargetsForm),
        nameof(QualificationIntent.TargetsSlot),
        nameof(QualificationIntent.TargetsGroup)
    ];

    private static readonly string[] ProgressionComputedPropertyNames =
    [
        nameof(ProgressionIntent.TargetsPopulation),
        nameof(ProgressionIntent.TargetsForm),
        nameof(ProgressionIntent.TargetsSlot),
        nameof(ProgressionIntent.TargetsGroup)
    ];

    private static object[][]? _qualificationIntentInequalityCaseRows;

    private static object[][] QualificationIntentInequalityCaseRows =>
        _qualificationIntentInequalityCaseRows ??= [.. QualificationIntentInequalityCases()];

    private static object[][]? _progressionIntentInequalityCaseRows;

    private static object[][] ProgressionIntentInequalityCaseRows =>
        _progressionIntentInequalityCaseRows ??= [.. ProgressionIntentInequalityCases()];

    public static TheoryData<int> QualificationIntentInequalityCaseIndexes()
    {
        var data = new TheoryData<int>();
        for (var index = 0; index < QualificationIntentInequalityCaseRows.Length; index++)
        {
            data.Add(index);
        }

        return data;
    }

    public static TheoryData<int> ProgressionIntentInequalityCaseIndexes()
    {
        var data = new TheoryData<int>();
        for (var index = 0; index < ProgressionIntentInequalityCaseRows.Length; index++)
        {
            data.Add(index);
        }

        return data;
    }

    private static IEnumerable<object[]> QualificationIntentInequalityCases()
    {
        var destinationStageId = StageId.New();
        var overallPopulation = new QualificationIntent(
            IntentId.New(),
            1,
            QualificationIntentSourceKind.Overall,
            1,
            2,
            destinationStageId);

        yield return
        [
            nameof(QualificationIntent.Destination),
            overallPopulation,
            new QualificationIntent(
                overallPopulation.Id,
                overallPopulation.Order,
                overallPopulation.SourceKind,
                overallPopulation.PositionFrom,
                overallPopulation.PositionTo,
                StageId.New())
        ];
        yield return
        [
            nameof(QualificationIntent.Id),
            overallPopulation,
            new QualificationIntent(
                IntentId.New(),
                overallPopulation.Order,
                overallPopulation.SourceKind,
                overallPopulation.PositionFrom,
                overallPopulation.PositionTo,
                overallPopulation.DestinationStageId)
        ];
        yield return
        [
            nameof(QualificationIntent.Order),
            overallPopulation,
            new QualificationIntent(
                overallPopulation.Id,
                2,
                overallPopulation.SourceKind,
                overallPopulation.PositionFrom,
                overallPopulation.PositionTo,
                overallPopulation.DestinationStageId)
        ];
        yield return
        [
            nameof(QualificationIntent.SourceKind),
            overallPopulation,
            new QualificationIntent(
                overallPopulation.Id,
                overallPopulation.Order,
                QualificationIntentSourceKind.EachGroup,
                overallPopulation.PositionFrom,
                overallPopulation.PositionTo,
                overallPopulation.DestinationStageId)
        ];
        yield return
        [
            nameof(QualificationIntent.PositionFrom),
            overallPopulation,
            new QualificationIntent(
                overallPopulation.Id,
                overallPopulation.Order,
                overallPopulation.SourceKind,
                2,
                overallPopulation.PositionTo,
                overallPopulation.DestinationStageId)
        ];
        yield return
        [
            nameof(QualificationIntent.PositionTo),
            overallPopulation,
            new QualificationIntent(
                overallPopulation.Id,
                overallPopulation.Order,
                overallPopulation.SourceKind,
                overallPopulation.PositionFrom,
                3,
                overallPopulation.DestinationStageId)
        ];
        yield return
        [
            nameof(QualificationIntent.DestinationStageId),
            overallPopulation,
            new QualificationIntent(
                overallPopulation.Id,
                overallPopulation.Order,
                overallPopulation.SourceKind,
                overallPopulation.PositionFrom,
                overallPopulation.PositionTo,
                StageId.New())
        ];

        var groupId = GroupId.New();
        var singleGroup = new QualificationIntent(
            IntentId.New(),
            1,
            QualificationIntentSourceKind.SingleGroup,
            1,
            1,
            destinationStageId,
            groupId);
        yield return
        [
            nameof(QualificationIntent.GroupId),
            singleGroup,
            new QualificationIntent(
                singleGroup.Id,
                singleGroup.Order,
                singleGroup.SourceKind,
                singleGroup.PositionFrom,
                singleGroup.PositionTo,
                singleGroup.DestinationStageId,
                GroupId.New())
        ];

        var acrossGroups = new QualificationIntent(
            IntentId.New(),
            1,
            QualificationIntentSourceKind.AcrossGroups,
            1,
            1,
            destinationStageId,
            acrossGroupsPosition: 2);
        yield return
        [
            nameof(QualificationIntent.AcrossGroupsPosition),
            acrossGroups,
            new QualificationIntent(
                acrossGroups.Id,
                acrossGroups.Order,
                acrossGroups.SourceKind,
                acrossGroups.PositionFrom,
                acrossGroups.PositionTo,
                acrossGroups.DestinationStageId,
                acrossGroupsPosition: 3)
        ];

        var withCondition = new QualificationIntent(
            IntentId.New(),
            1,
            QualificationIntentSourceKind.Overall,
            1,
            1,
            destinationStageId,
            condition: QualificationCondition.PointsAtLeast(4));
        yield return
        [
            nameof(QualificationIntent.Condition),
            withCondition,
            new QualificationIntent(
                withCondition.Id,
                withCondition.Order,
                withCondition.SourceKind,
                withCondition.PositionFrom,
                withCondition.PositionTo,
                withCondition.DestinationStageId,
                condition: QualificationCondition.PointsAtLeast(5))
        ];

        var withSlots = new QualificationIntent(
            IntentId.New(),
            1,
            QualificationIntentSourceKind.Overall,
            1,
            2,
            destinationStageId,
            destinationSlotKeys: ["A", "B"]);
        yield return
        [
            nameof(QualificationIntent.DestinationSlotKeys),
            withSlots,
            new QualificationIntent(
                withSlots.Id,
                withSlots.Order,
                withSlots.SourceKind,
                withSlots.PositionFrom,
                withSlots.PositionTo,
                withSlots.DestinationStageId,
                destinationSlotKeys: ["B", "A"])
        ];

        var withGroups = new QualificationIntent(
            IntentId.New(),
            1,
            QualificationIntentSourceKind.Overall,
            1,
            2,
            destinationStageId,
            destinationGroupIds: [GroupId.New(), GroupId.New()]);
        yield return
        [
            nameof(QualificationIntent.DestinationGroupIds),
            withGroups,
            new QualificationIntent(
                withGroups.Id,
                withGroups.Order,
                withGroups.SourceKind,
                withGroups.PositionFrom,
                withGroups.PositionTo,
                withGroups.DestinationStageId,
                destinationGroupIds: [withGroups.DestinationGroupIds[1], withGroups.DestinationGroupIds[0]])
        ];

        yield return
        [
            nameof(QualificationIntent.DestinationForm),
            overallPopulation,
            new QualificationIntent(
                overallPopulation.Id,
                overallPopulation.Order,
                overallPopulation.SourceKind,
                overallPopulation.PositionFrom,
                overallPopulation.PositionTo,
                overallPopulation.DestinationStageId,
                destinationForm: true)
        ];
    }

    private static IEnumerable<object[]> ProgressionIntentInequalityCases()
    {
        var destinationStageId = StageId.New();
        var roundId = RoundId.New();
        var population = new ProgressionIntent(
            IntentId.New(),
            1,
            roundId,
            ProgressionOutcome.Winner,
            destinationStageId);

        yield return
        [
            nameof(ProgressionIntent.Destination),
            population,
            new ProgressionIntent(
                population.Id,
                population.Order,
                population.RoundId,
                population.Outcome,
                StageId.New())
        ];
        yield return
        [
            nameof(ProgressionIntent.Id),
            population,
            new ProgressionIntent(
                IntentId.New(),
                population.Order,
                population.RoundId,
                population.Outcome,
                population.DestinationStageId)
        ];
        yield return
        [
            nameof(ProgressionIntent.Order),
            population,
            new ProgressionIntent(
                population.Id,
                2,
                population.RoundId,
                population.Outcome,
                population.DestinationStageId)
        ];
        yield return
        [
            nameof(ProgressionIntent.RoundId),
            population,
            new ProgressionIntent(
                population.Id,
                population.Order,
                RoundId.New(),
                population.Outcome,
                population.DestinationStageId)
        ];
        yield return
        [
            nameof(ProgressionIntent.Outcome),
            population,
            new ProgressionIntent(
                population.Id,
                population.Order,
                population.RoundId,
                ProgressionOutcome.Loser,
                population.DestinationStageId)
        ];
        yield return
        [
            nameof(ProgressionIntent.DestinationStageId),
            population,
            new ProgressionIntent(
                population.Id,
                population.Order,
                population.RoundId,
                population.Outcome,
                StageId.New())
        ];

        var withSlots = new ProgressionIntent(
            IntentId.New(),
            1,
            roundId,
            ProgressionOutcome.Winner,
            destinationStageId,
            destinationSlotKeys: ["A", "B"]);
        yield return
        [
            nameof(ProgressionIntent.DestinationSlotKeys),
            withSlots,
            new ProgressionIntent(
                withSlots.Id,
                withSlots.Order,
                withSlots.RoundId,
                withSlots.Outcome,
                withSlots.DestinationStageId,
                destinationSlotKeys: ["B", "A"])
        ];

        var withGroups = new ProgressionIntent(
            IntentId.New(),
            1,
            roundId,
            ProgressionOutcome.Winner,
            destinationStageId,
            destinationGroupIds: [GroupId.New(), GroupId.New()]);
        yield return
        [
            nameof(ProgressionIntent.DestinationGroupIds),
            withGroups,
            new ProgressionIntent(
                withGroups.Id,
                withGroups.Order,
                withGroups.RoundId,
                withGroups.Outcome,
                withGroups.DestinationStageId,
                destinationGroupIds: [withGroups.DestinationGroupIds[1], withGroups.DestinationGroupIds[0]])
        ];

        yield return
        [
            nameof(ProgressionIntent.DestinationForm),
            population,
            new ProgressionIntent(
                population.Id,
                population.Order,
                population.RoundId,
                population.Outcome,
                population.DestinationStageId,
                destinationForm: true)
        ];
    }

    private static HashSet<string> StoredPropertyNames(Type intentType, string[] excludedNames)
    {
        var excluded = excludedNames.ToHashSet(StringComparer.Ordinal);
        return intentType
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetMethod?.IsStatic != true && !excluded.Contains(property.Name))
            .Select(property => property.Name)
            .ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public void QualificationIntent_all_stored_properties_participate_in_equality()
    {
        var stored = StoredPropertyNames(typeof(QualificationIntent), QualificationComputedPropertyNames);
        var covered = QualificationIntentInequalityCases().Select(c => (string)c[0]).ToHashSet();

        covered.Should().BeEquivalentTo(stored);
    }

    [Theory]
    [MemberData(nameof(QualificationIntentInequalityCaseIndexes))]
    public void QualificationIntent_Equals_and_GetHashCode_detect_property_change(int caseIndex)
    {
        var row = QualificationIntentInequalityCaseRows[caseIndex];
        var left = (QualificationIntent)row[1];
        var right = (QualificationIntent)row[2];
        left.Equals(right).Should().BeFalse();
        left.GetHashCode().Should().NotBe(right.GetHashCode());
    }

    [Fact]
    public void ProgressionIntent_all_stored_properties_participate_in_equality()
    {
        var stored = StoredPropertyNames(typeof(ProgressionIntent), ProgressionComputedPropertyNames);
        var covered = ProgressionIntentInequalityCases().Select(c => (string)c[0]).ToHashSet();

        covered.Should().BeEquivalentTo(stored);
    }

    [Theory]
    [MemberData(nameof(ProgressionIntentInequalityCaseIndexes))]
    public void ProgressionIntent_Equals_and_GetHashCode_detect_property_change(int caseIndex)
    {
        var row = ProgressionIntentInequalityCaseRows[caseIndex];
        var left = (ProgressionIntent)row[1];
        var right = (ProgressionIntent)row[2];
        left.Equals(right).Should().BeFalse();
        left.GetHashCode().Should().NotBe(right.GetHashCode());
    }
}
