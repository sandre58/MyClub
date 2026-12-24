// -----------------------------------------------------------------------
// <copyright file="ReplaceStageQualificationRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: replace QualificationRules on a Stage (thin authoring).
/// Authoring is intent-based only: each intent expands to Position paths at commit.
/// </summary>
public static class ReplaceStageQualificationRules
{
    /// <summary>
    /// Replaces qualification rules from authoring intents (null/empty clears).
    /// </summary>
    public static void Execute(
        Stage sourceStage,
        StageDraws draws,
        IReadOnlyList<QualificationIntentSpec>? intents,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match>? upstreamMatches = null)
    {
        ArgumentNullException.ThrowIfNull(sourceStage);
        ArgumentNullException.ThrowIfNull(clock);

        QualificationRules? afterRules;
        if (intents is null || intents.Count == 0)
        {
            afterRules = null;
        }
        else
        {
            var domainIntents = new List<QualificationIntent>(intents.Count);
            foreach (var spec in intents)
            {
                ArgumentNullException.ThrowIfNull(spec);
                domainIntents.Add(RequestedRuleValue.Build(() => ToDomainIntent(spec)));
            }

            EnsureConsistentIntents(domainIntents);
            var groupOrder = sourceStage.Groups.Select(g => g.Id).ToArray();
            afterRules = QualificationRules.FromIntents(domainIntents, groupOrder);
        }

        EnsureAndApply(sourceStage, draws, afterRules, clock, competitionStages, upstreamMatches);
    }

    private static void EnsureAndApply(
        Stage stage,
        StageDraws draws,
        QualificationRules? afterRules,
        IClock clock,
        IReadOnlyList<Stage>? competitionStages,
        IReadOnlyList<Match>? upstreamMatches)
    {
        var applyWitness = QualificationResolutionApplyWitness.Verify(stage, competitionStages);
        if (stage.Status is StageStatus.Completed || !applyWitness.HasAppliedResolution)
        {
            StructureOperationalExitEditGuard.Ensure(stage, upstreamMatches ?? [], "Qualification rules");
        }

        if (competitionStages is not null)
        {
            StructureReadyConsumerFeedGate.EnsureQualificationReplaceAllowed(stage, afterRules, competitionStages);
            if (afterRules is not null)
            {
                CupPlaceableSlotDestinationGuard.EnsureQualificationDestinations(afterRules, competitionStages);
            }

            SwissSlotDestinationAuthoring.EnsureQualification(stage, afterRules, competitionStages);
        }

        if (GroupReferences.HasMissingSourceGroup(stage, afterRules))
        {
            throw new ApplicationFailureException(
                $"Qualification rules use a group that stage '{stage.Id}' does not have.",
                ApplicationErrorCodes.QualificationGroupNotFound);
        }

        if (GroupReferences.HasMissingDestinationGroup(
                afterRules?.Paths.Select(path => path.Destination) ?? [],
                competitionStages ?? []))
        {
            throw new ApplicationFailureException(
                "Qualification rules target a group that does not exist.",
                ApplicationErrorCodes.DanglingFeedTarget);
        }

        StructureAppliedDrawFeedRulesChangeGate.EnsureQualificationReplaceAllowed(stage, draws, afterRules);
        stage.ReplaceQualificationRules(afterRules, clock, applyWitness);
    }

    // Refusals that the intents alone decide; Expand repeats them next to group-dependent ones.
    private static void EnsureConsistentIntents(List<QualificationIntent> intents)
    {
        if (intents.DistinctBy(intent => intent.Order).Count() != intents.Count
            || intents.DistinctBy(intent => intent.Id).Count() != intents.Count)
        {
            throw Invalid(
                "Qualification intent orders and ids must be unique.",
                RulesErrorCodes.QualificationPathInvalid);
        }

        foreach (var intent in intents.Where(i => i.SourceKind is not QualificationIntentSourceKind.EachGroup))
        {
            var destinations = intent.TargetsSlot ? intent.DestinationSlotKeys.Count : intent.DestinationGroupIds.Count;
            if (destinations > 0 && destinations != intent.PositionTo - intent.PositionFrom + 1)
            {
                throw Invalid(
                    "Qualification destination count must equal the number of positions.",
                    RulesErrorCodes.QualificationPathInvalid);
            }
        }

        var slots = intents
            .SelectMany(intent => intent.DestinationSlotKeys.Select(key => (intent.DestinationStageId, key)))
            .ToArray();
        if (slots.Distinct().Count() != slots.Length)
        {
            throw Invalid(
                "Qualification intents must target unique slot destinations.",
                RulesErrorCodes.QualificationDestinationInvalid);
        }
    }

    private static ApplicationFailureException Invalid(string message, string code) =>
        new(message, code, ApplicationErrorCategory.Invalid);

    private static QualificationIntent ToDomainIntent(QualificationIntentSpec spec)
    {
        if (!Enum.IsDefined(spec.SourceKind))
        {
            throw new ApplicationFailureException(
                $"Unknown qualification intent source kind '{spec.SourceKind}'.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        var destinationGroupIds = spec.DestinationGroupIds is { Count: > 0 }
            ? spec.DestinationGroupIds.Select(id => new GroupId(id)).ToArray()
            : null;
        return new QualificationIntent(
            new IntentId(spec.IntentId),
            spec.Order,
            spec.SourceKind,
            spec.PositionFrom,
            spec.PositionTo,
            new StageId(spec.DestinationStageId),
            spec.GroupId is { } g ? new GroupId(g) : null,
            spec.AcrossGroupsPosition,
            spec.MinimumPoints is { } pts ? QualificationCondition.PointsAtLeast(pts) : null,
            spec.DestinationSlotKeys is { Count: > 0 } ? spec.DestinationSlotKeys : null,
            destinationGroupIds,
            spec.DestinationForm);
    }
}

/// <summary>
/// Application DTO for one qualification authoring intent.
/// </summary>
public sealed record QualificationIntentSpec(
    Guid IntentId,
    int Order,
    QualificationIntentSourceKind SourceKind,
    int PositionFrom,
    int PositionTo,
    Guid DestinationStageId,
    Guid? GroupId = null,
    int? AcrossGroupsPosition = null,
    int? MinimumPoints = null,
    IReadOnlyList<string>? DestinationSlotKeys = null,
    IReadOnlyList<Guid>? DestinationGroupIds = null,
    bool DestinationForm = false);
