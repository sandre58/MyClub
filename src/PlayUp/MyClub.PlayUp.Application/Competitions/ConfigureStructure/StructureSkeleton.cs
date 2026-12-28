// -----------------------------------------------------------------------
// <copyright file="StructureSkeleton.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Shared form materialization for structure intents.
/// Skeleton = topology capacity only — no DrawRules, relations, or population.
/// </summary>
internal static class StructureSkeleton
{
    /// <summary>
    /// Single source of truth: infers format from stage topology (null when unstructured).
    /// Use for read projections and command routing — do not duplicate this predicate elsewhere.
    /// </summary>
    public static StructureFormatKind? InferFormat(Stage stage) => stage.IsSwiss ? StructureFormatKind.Swiss : stage.Rounds.Count > 0 ? StructureFormatKind.Cup : stage.Groups.Count > 0 ? StructureFormatKind.Groups : stage.Matchdays.Count > 0 ? StructureFormatKind.Championship : null;

    /// <summary>
    /// Organizer-facing configured matchdays for Championship / Groups hero and topology.
    /// Excludes the lone technical empty seed from <see cref="BuildChampionship"/> / <see cref="BuildGroups"/>.
    /// </summary>
    internal static int ResolveConfiguredMatchdayCount(Stage stage, StructureFormatKind? format)
    {
        if (format is not (StructureFormatKind.Championship or StructureFormatKind.Groups) ||
            stage.Matchdays.Count != 1)
        {
            return stage.Matchdays.Count;
        }

        var sole = stage.Matchdays[0];
        return sole.Fixtures.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// Counts distinct matches attached to the stage topology.
    /// </summary>
    public static int CountAttachedMatches(Stage stage) =>
        stage.Matchdays.SelectMany(matchday => matchday.Fixtures)
            .Concat(stage.Rounds.SelectMany(round => round.Fixtures))
            .SelectMany(fixture => fixture.MatchIds)
            .Distinct()
            .Count();

    /// <summary>
    /// Replaces the topology of an existing stage with the one of <paramref name="intent" />.
    /// Groups keep their identity by position. Exit rules that use a removed group are removed;
    /// the rebuild is refused when such a rule belongs to another stage that is not Draft, or when
    /// the change to the rules of this stage would break the feed of a Ready stage, or when the stage
    /// has progression rules and the requested cup differs from the current one (the same cup is left as is).
    /// </summary>
    public static StructureRebuildImpact Rebuild(
        Competition competition,
        Stage stage,
        StageDraws draws,
        StructureIntent intent,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (stage.Regulation.ProgressionRules is not null && IsSameCup(stage, intent))
        {
            return new StructureRebuildImpact(0, 0, 0, 0, 0, 0, false, false);
        }

        GroupId[] previousOrder = [.. stage.Groups.Select(group => group.Id)];
        var keptGroupCount = intent.Format == StructureFormatKind.Groups ? intent.GroupCapacities.Count : 0;
        var removed = previousOrder.Skip(keptGroupCount).ToHashSet();
        Stage[] referencingPeers =
        [
            .. competitionStages.Where(peer => !peer.Id.Equals(stage.Id) && peer.ReferencesAnyGroup(removed))
        ];

        if (referencingPeers.FirstOrDefault(peer => !peer.Capabilities.CanEditStructure) is { } locked)
        {
            throw new ApplicationFailureException(
                $"Stage '{locked.Id}' targets a removed group and cannot be modified while its status is '{locked.Status}'.",
                ApplicationErrorCodes.StructureNotMutable);
        }

        if (previousOrder.Length > 0
            && previousOrder.Length != keptGroupCount
            && stage.Regulation.QualificationRules is { } ownRules)
        {
            // Checked before any mutation: added groups do not exist yet, only their number matters here.
            GroupId[] nextOrder =
            [
                .. previousOrder.Take(keptGroupCount),
                .. Enumerable.Range(0, Math.Max(0, keptGroupCount - previousOrder.Length)).Select(_ => GroupId.New())
            ];
            StructureReadyConsumerFeedGate.EnsureQualificationReplaceAllowed(
                stage,
                ownRules.WithSourceGroups(removed, previousOrder, nextOrder).Rules,
                competitionStages);
        }

        var impact = Clear(competition, stage, draws, keptGroupCount, clock, competitionStages);
        Apply(
            competition,
            stage,
            draws,
            intent,
            competition.Regulation.EntryRules,
            competition.Regulation.StandingRules,
            clock,
            competitionStages);

        var removedQualification = 0;
        var removedProgression = 0;
        if (previousOrder.Length > 0 && previousOrder.Length != stage.Groups.Count)
        {
            removedQualification = stage.ReconcileSourceGroupRules(removed, previousOrder, clock);
        }

        foreach (var peer in referencingPeers)
        {
            var (qualification, progression) = peer.RemoveDestinationGroupRules(removed, clock);
            removedQualification += qualification;
            removedProgression += progression;
        }

        return impact with
        {
            RemovedQualificationPaths = removedQualification,
            RemovedProgressionPaths = removedProgression
        };
    }

    private static bool IsSameCup(Stage stage, StructureIntent intent) =>
        intent.Format is StructureFormatKind.Cup
        && (intent.IsCupTree
            ? stage.CupShape is { } shape
              && shape.FirstRoundConfrontations == intent.FirstRoundConfrontations
              && shape.RoundCount == intent.CupRoundCount
              && shape.ThirdPlaceEnabled == intent.ThirdPlaceEnabled
            : stage.CupShape is null && stage.Slots.Count == intent.BracketSize);

    /// <summary>
    /// Clears topology (including DrawRules) and returns an impact snapshot.
    /// </summary>
    public static StructureRebuildImpact Clear(
        Competition competition,
        Stage stage,
        StageDraws draws,
        IClock clock,
        IReadOnlyList<Stage> competitionStages) =>
        Clear(competition, stage, draws, keptGroupCount: 0, clock, competitionStages);

    private static StructureRebuildImpact Clear(
        Competition competition,
        Stage stage,
        StageDraws draws,
        int keptGroupCount,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        stage.EnsureNoProgressionRulesForTreeReplacement();

        var impact = new StructureRebuildImpact(
            stage.Matchdays.Count,
            stage.Groups.Count,
            stage.Rounds.Count,
            stage.Slots.Count,
            stage.DirectAssignments.Count,
            stage.CompositionEntries.Count,
            stage.Regulation.DrawRules is not null,
            stage.SwissSettings is not null);

        if (!stage.Capabilities.CanEditStructure)
        {
            throw new DomainException(
                $"Structure cannot be modified when status is '{stage.Status}'.",
                StageErrorCodes.StructureLocked);
        }

        var structure = CompetitionStructure.Create(competition, competitionStages);
        var slotKeys = stage.Slots.Select(static slot => slot.SlotKey).ToArray();
        structure.ClearInboundProgressionSlotTargets(stage, slotKeys, clock);

        stage.ClearSwissConfiguration();

        foreach (var round in stage.Rounds.ToList())
        {
            stage.RemoveRound(round.Id, clock);
        }

        foreach (var matchday in stage.Matchdays.ToList())
        {
            stage.RemoveMatchday(matchday.Id, clock);
        }

        // BracketPairs after fixtures (rounds/matchdays) so referenced PairKeys can be cleared.
        stage.ClearBracketPairs();

        stage.EmptyGroups();
        foreach (var group in stage.Groups.Skip(keptGroupCount).ToList())
        {
            stage.RemoveGroup(group.Id, clock);
        }

        foreach (var slot in stage.Slots.ToList())
        {
            if (stage.DirectAssignments.Any(a =>
                    string.Equals(a.SlotKey, slot.SlotKey, StringComparison.Ordinal)))
            {
                stage.ClearSlotAssignment(slot.SlotKey, clock);
            }

            structure.RemoveSlotClearingInboundFeeds(stage, slot.SlotKey, clock);
        }

        stage.ClearCompositionEntries(clock);
        StageDrawService.ReplaceDrawRules(stage, draws, null, clock);
        stage.ClearCupShape();
        return impact;
    }

    /// <summary>
    /// Materializes form from <paramref name="intent" /> without seeding DrawRules or relations.
    /// </summary>
    public static void Apply(
        Competition competition,
        Stage stage,
        StageDraws draws,
        StructureIntent intent,
        EntryRules entryRules,
        StandingRules standingDefaults,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        switch (intent.Format)
        {
            case StructureFormatKind.Championship:
                BuildChampionship(stage, draws, clock);
                break;
            case StructureFormatKind.Groups:
                BuildGroups(stage, draws, intent.GroupCapacities, clock);
                break;
            case StructureFormatKind.Cup:
                EnsureCupIntentFitsEntryRules(entryRules, intent);
                if (intent.IsCupTree)
                {
                    BuildCupTree(competition, stage, draws, intent, clock, competitionStages);
                }
                else
                {
                    BuildCup(stage, draws, intent.BracketSize, clock);
                }

                break;
            case StructureFormatKind.Swiss:
                BuildSwiss(stage, draws, intent, entryRules, clock);
                break;
            default:
                throw new ApplicationFailureException(
                    $"Unknown structure format '{intent.Format}'.",
                    ApplicationErrorCodes.InvalidStructureIntent);
        }

        AlignStandingRulesForIntent(stage, intent.Format, standingDefaults, clock);

        // Domain gate: MatchGenerationFormat only on RR topology (Championship / Groups).
        // Cup / Swiss must not call SetMatchGenerationFormat (rounds / SwissSettings).
        if (intent.Format is StructureFormatKind.Championship or StructureFormatKind.Groups)
        {
            stage.SetMatchGenerationFormat(intent.MatchGenerationFormat);
        }
    }

    /// <summary>
    /// Ensures rebuild intents keep the existing format kind when the stage is already structured.
    /// </summary>
    public static void EnsureSameKind(Stage stage, StructureFormatKind intentFormat)
    {
        var current = InferFormat(stage);
        if (current is null)
        {
            return;
        }

        if (current != intentFormat)
        {
            throw new ApplicationFailureException(
                $"Stage format '{current}' cannot be changed to '{intentFormat}' after creation.",
                ApplicationErrorCodes.StructureFormatImmutable);
        }
    }

    private static void AlignStandingRulesForIntent(
        Stage stage,
        StructureFormatKind format,
        StandingRules standingDefaults,
        IClock clock)
    {
        if (format is StructureFormatKind.Cup)
        {
            stage.ClearStandingRules(clock);
            return;
        }

        stage.SeedStandingRules(standingDefaults, clock);
    }

    internal static void EnsureCupIntentFitsEntryRules(
        EntryRules entryRules,
        StructureIntent intent)
    {
        if (intent.Format is not StructureFormatKind.Cup)
        {
            return;
        }

        try
        {
            if (intent.IsCupTree)
            {
                entryRules.EnsureCupTreeFirstRoundFits(intent.FirstRoundConfrontations!.Value);
                return;
            }

            if (intent.BracketSize is var bracketSize)
            {
                entryRules.EnsureCupBracketSizeFits(bracketSize);
            }
        }
        catch (DomainException ex)
        {
            throw new ApplicationFailureException(
                ex.Message,
                ex.Code,
                ApplicationErrorCategory.Conflict);
        }
    }

    /// <summary>
    /// Largest first-round entry slot count among cup stages (shaped tree or legacy bracket).
    /// </summary>
    public static int MaxCupFirstRoundEntrySlots(IReadOnlyList<Stage> stages)
    {
        var max = 0;
        foreach (var stage in stages)
        {
            if (stage.CupShape is { } shape)
            {
                max = Math.Max(max, shape.EntrySlotCount);
                continue;
            }

            if (InferFormat(stage) is StructureFormatKind.Cup && stage.Slots.Count > 0)
            {
                max = Math.Max(max, stage.Slots.Count);
            }
        }

        return max;
    }

    private static void BuildChampionship(Stage stage, StageDraws draws, IClock clock)
    {
        // Minimal technical skeleton seed. Not part of StructureIntent
        // and does not represent the championship matchday count.
        const int initialMatchdaySeedCount = 1;
        for (var number = 1; number <= initialMatchdaySeedCount; number++)
        {
            stage.AddMatchday(number, clock);
        }

        StageDrawService.ReplaceDrawRules(stage, draws, null, clock);
    }

    private static void BuildGroups(Stage stage, StageDraws draws, IReadOnlyList<int> groupCapacities, IClock clock)
    {
        for (var index = 0; index < groupCapacities.Count; index++)
        {
            if (index < stage.Groups.Count)
            {
                var groupId = stage.Groups[index].Id;
                stage.SetGroupCapacity(groupId, groupCapacities[index], pendingInboundFeeds: 0);
                stage.RenameGroup(groupId, GroupLabel(index));
            }
            else
            {
                stage.AddGroup(GroupLabel(index), groupCapacities[index], clock);
            }
        }

        // Technical initial match structure — not a product matchday-count contract.
        stage.AddMatchday(1, clock);
        StageDrawService.ReplaceDrawRules(stage, draws, null, clock);
    }

    private static void BuildCup(Stage stage, StageDraws draws, int bracketSize, IClock clock)
    {
        stage.ClearStandingRules(clock);
        stage.AddRound("Tour principal", clock);
        for (var index = 1; index <= bracketSize; index++)
        {
            stage.AddSlot($"S{index}");
        }

        stage.SeedEntryRoundBracketPairs();
        StageDrawService.ReplaceDrawRules(stage, draws, null, clock);
    }

    private static void BuildCupTree(
        Competition competition,
        Stage stage,
        StageDraws draws,
        StructureIntent intent,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        stage.ClearStandingRules(clock);
        var shape = CupShape.Create(
            intent.FirstRoundConfrontations!.Value,
            intent.CupRoundCount!.Value,
            intent.ThirdPlaceEnabled);
        StructureForCupTreeMaterialize(competition, stage, competitionStages)
            .MaterializeCupTree(stage, shape, clock);
        StageDrawService.ReplaceDrawRules(stage, draws, null, clock);
    }

    /// <summary>
    /// Builds the competition structure used to materialize a cup tree.
    /// Stage birth may supply only the new stage: the competition already lists that id,
    /// and a stage with no slots cannot yet receive inbound feeds.
    /// </summary>
    private static CompetitionStructure StructureForCupTreeMaterialize(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        var loaded = competitionStages.Any(candidate => candidate.Id.Equals(stage.Id))
            ? competitionStages
            : [stage, .. competitionStages];
        var complete = competition.StageIds.All(stageId => loaded.Any(candidate => candidate.Id.Equals(stageId)));
        return complete || stage.Slots.Count > 0
            ? CompetitionStructure.Create(competition, loaded)
            : CompetitionStructure.CreateForUnfedStage(stage);
    }

    private static void BuildSwiss(Stage stage, StageDraws draws, StructureIntent intent, EntryRules entryRules, IClock clock)
    {
        StageDrawService.ReplaceDrawRules(stage, draws, null, clock);
        var teamCount = intent.SwissTeamCount
                        ?? throw new ApplicationFailureException(
                            "Swiss format requires a team count.",
                            RulesErrorCodes.EntryRulesInvalid,
                            ApplicationErrorCategory.Conflict);
        stage.SetSwissSettings(new SwissSettings(intent.SwissRoundCount, teamCount), entryRules);
    }

    private static string GroupLabel(int index) =>
        index < 26 ? ((char)('A' + index)).ToString() : $"G{index + 1}";
}
