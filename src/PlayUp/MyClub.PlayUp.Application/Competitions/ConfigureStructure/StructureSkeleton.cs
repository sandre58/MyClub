// -----------------------------------------------------------------------
// <copyright file="StructureSkeleton.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;
using MyClub.PlayUp.Domain.Common;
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
        if (format is not (StructureFormatKind.Championship or StructureFormatKind.Groups) || stage.Matchdays.Count != 1)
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
    /// Clears topology (including DrawRules) and returns an impact snapshot.
    /// </summary>
    public static StructureRebuildImpact Clear(Stage stage, IClock clock, IReadOnlyList<Stage> competitionStages)
    {
        var impact = new StructureRebuildImpact(
            ClearedMatchdays: stage.Matchdays.Count,
            ClearedGroups: stage.Groups.Count,
            ClearedRounds: stage.Rounds.Count,
            ClearedSlots: stage.Slots.Count,
            ClearedDirectAssignments: stage.DirectAssignments.Count,
            ClearedCompositionEntries: stage.CompositionEntries.Count,
            ClearedDrawRules: stage.Regulation.DrawRules is not null,
            ClearedSwissSettings: stage.SwissSettings is not null);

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

        foreach (var group in stage.Groups.ToList())
        {
            stage.RemoveGroup(group.Id, clock);
        }

        foreach (var slot in stage.Slots.ToList())
        {
            if (stage.DirectAssignments.Any(a =>
                    string.Equals(a.SlotKey, slot.SlotKey, StringComparison.Ordinal)))
            {
                stage.ClearSlotAssignment(slot.SlotKey);
            }

            stage.RemoveSlotForStructureRebuild(slot.SlotKey, competitionStages, clock);
        }

        stage.ClearCompositionEntries(clock);
        stage.ReplaceDrawRules(null, clock);
        stage.SetPlacesPerGroup(null);
        stage.ClearCupShape();
        return impact;
    }

    /// <summary>
    /// Materializes form from <paramref name="intent"/> without seeding DrawRules or relations.
    /// </summary>
    public static void Apply(
        Stage stage,
        StructureIntent intent,
        EntryRules entryRules,
        StandingRules standingDefaults,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        switch (intent.Format)
        {
            case StructureFormatKind.Championship:
                BuildChampionship(stage, clock);
                break;
            case StructureFormatKind.Groups:
                BuildGroups(stage, intent.GroupCount, intent.ParticipantsPerGroup, clock);
                break;
            case StructureFormatKind.Cup:
                EnsureCupIntentFitsEntryRules(entryRules, intent);
                if (intent.IsCupTree)
                {
                    BuildCupTree(stage, intent, clock, competitionStages);
                }
                else
                {
                    BuildCup(stage, intent.BracketSize, clock);
                }

                break;
            case StructureFormatKind.Swiss:
                BuildSwiss(stage, intent, entryRules, clock);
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

            if (intent.BracketSize is int bracketSize)
            {
                entryRules.EnsureCupBracketSizeFits(bracketSize);
            }
        }
        catch (DomainException ex)
        {
            throw new ApplicationFailureException(
                ex.Message,
                ex.Code ?? RulesErrorCodes.EntryRulesInvalid);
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
            if (stage.CupShape is CupShape shape)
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

    private static void BuildChampionship(Stage stage, IClock clock)
    {
        // Minimal technical skeleton seed. Not part of StructureIntent
        // and does not represent the championship matchday count.
        const int initialMatchdaySeedCount = 1;
        for (var number = 1; number <= initialMatchdaySeedCount; number++)
        {
            stage.AddMatchday(number, clock);
        }

        stage.ReplaceDrawRules(null, clock);
    }

    private static void BuildGroups(Stage stage, int groupCount, int participantsPerGroup, IClock clock)
    {
        for (var index = 0; index < groupCount; index++)
        {
            stage.AddGroup(GroupLabel(index), clock);
        }

        // Technical initial match structure — not a product matchday-count contract.
        stage.AddMatchday(1, clock);
        stage.SetPlacesPerGroup(participantsPerGroup);
        stage.ReplaceDrawRules(null, clock);
    }

    private static void BuildCup(Stage stage, int bracketSize, IClock clock)
    {
        stage.ClearStandingRules(clock);
        stage.AddRound("Tour principal", clock);
        for (var index = 1; index <= bracketSize; index++)
        {
            stage.AddSlot($"S{index}");
        }

        stage.SeedEntryRoundBracketPairs();
        stage.ReplaceDrawRules(null, clock);
    }

    private static void BuildCupTree(
        Stage stage,
        StructureIntent intent,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        stage.ClearStandingRules(clock);
        var shape = CupShape.Create(
            intent.FirstRoundConfrontations!.Value,
            intent.CupRoundCount!.Value,
            intent.ThirdPlaceEnabled);
        stage.MaterializeCupTree(shape, clock, competitionStages);
        stage.ReplaceDrawRules(null, clock);
    }

    private static void BuildSwiss(Stage stage, StructureIntent intent, EntryRules entryRules, IClock clock)
    {
        stage.ReplaceDrawRules(null, clock);
        var teamCount = intent.SwissTeamCount
                        ?? throw new ApplicationFailureException(
                            "Swiss format requires a team count.",
                            RulesErrorCodes.EntryRulesInvalid);
        stage.SetSwissSettings(new SwissSettings(intent.SwissRoundCount, teamCount), entryRules);
    }

    private static string GroupLabel(int index) =>
        index < 26 ? ((char)('A' + index)).ToString() : $"G{index + 1}";
}
