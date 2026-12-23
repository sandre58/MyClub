// -----------------------------------------------------------------------
// <copyright file="NeedsAttentionAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Progression;
using MyClub.PlayUp.Domain.Qualification;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Assembles Needs Attention items from competition state (derived; never persisted).
/// </summary>
/// <remarks>
/// Normal incomplete stages / Finished matches without pending consequences are not attentions.
/// Scheduled / Live / Finished matches are not attentions by themselves.
/// Draw Draft / Published / Resolved / Applied / Cancelled are normal states — only NoSolution is attention.
/// Schedule NoSolution is not persisted today — omitted until a durable diagnostic exists.
/// Completion blockers are not Needs Attention (see <see cref="CompletionAnalyzer"/>).
/// Construction participant deficit (<c>InsufficientParticipants</c>) is Needs Attention only in Draft/Ready —
/// never after Start (forfait reducing actives does not reopen this attention).
/// </remarks>
public static class NeedsAttentionAssembler
{
    /// <summary>Draw resolution NoSolution.</summary>
    public const string SourceDrawNoSolution = "DrawNoSolution";

    /// <summary>Qualification destination empty while path is resolvable.</summary>
    public const string SourceQualificationPending = "QualificationPending";

    /// <summary>Qualification destination occupied by a different entry than standing implies.</summary>
    public const string SourceQualificationConflict = "QualificationConflict";

    /// <summary>Progression destination empty while fixture outcome is known.</summary>
    public const string SourceProgressionPending = "ProgressionPending";

    /// <summary>Progression destination occupied by a different entry than outcome implies.</summary>
    public const string SourceProgressionConflict = "ProgressionConflict";

    /// <summary>
    /// Fewer Active entries than EntryRules.MinimumTeams during construction (Draft/Ready only).
    /// </summary>
    public const string SourceInsufficientParticipants = "InsufficientParticipants";

    /// <summary>A non-completed phase stores at least one stale resolution occupant.</summary>
    public const string SourceResolutionPerime = "ResolutionPerime";

    /// <summary>A non-completed phase stores at least one indeterminate resolution occupant.</summary>
    public const string SourceResolutionIndetermine = "ResolutionIndetermine";

    /// <summary>Blocking severity.</summary>
    public const string SeverityBlocking = "Blocking";

    /// <summary>Non-blocking severity (drawer warning group).</summary>
    public const string SeverityWarning = "Warning";

    /// <summary>Attention params flag when a qualification conflict is merged with a périmé slot occupant.</summary>
    public const string QualificationCoalescedParam = "qualificationCoalesced";

    /// <summary>
    /// Builds Needs Attention for a competition.
    /// </summary>
    /// <param name="competition">Loaded competition.</param>
    /// <param name="stages">Competition stages (canonical).</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="matchesByStage">Full matches keyed by stage (Overview path).</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Needs Attention DTO.</returns>
    public static NeedsAttentionDto Assemble(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage) =>
        Assemble(competition, stages, drawsByStage, MatchAttentionSlice.FromMatchesByStage(matchesByStage), penaltiesByStage);

    /// <summary>
    /// Builds Needs Attention from projected match summary rows.
    /// </summary>
    /// <param name="competition">Loaded competition.</param>
    /// <param name="stages">Competition stages (canonical).</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="matchesByStage">Summary rows keyed by stage id.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Needs Attention DTO.</returns>
    public static NeedsAttentionDto Assemble(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage) =>
        Assemble(competition, stages, drawsByStage, MatchAttentionSlice.FromSummaryRows(matchesByStage), penaltiesByStage);

    /// <summary>
    /// Builds Needs Attention from projected match slices.
    /// </summary>
    /// <param name="competition">Loaded competition.</param>
    /// <param name="stages">Competition stages (canonical).</param>
    /// <param name="drawsByStage">Draws keyed by stage.</param>
    /// <param name="matchesByStage">Attention slices keyed by stage id.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Needs Attention DTO.</returns>
    public static NeedsAttentionDto Assemble(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        var items = new List<NeedsAttentionItemDto>();
        var coalescedQualificationSlots = new List<NeedsAttentionItemDto>();
        CollectInsufficientParticipants(competition, items);
        var matchSummariesByStage = ToMatchSummaryRowsByStage(matchesByStage);
        var resolutionByStage = ResolutionFreshnessDetector.Evaluate(
            competition,
            stages,
            drawsByStage,
            matchSummariesByStage,
            penaltiesByStage);
        var perimeSlotKeys = ResolutionPerimeSlotAttention.Build(resolutionByStage);
        foreach (var stage in stages)
        {
            CollectDrawNoSolutions(stage, drawsByStage.For(stage.Id), items);
            var matches = matchesByStage.TryGetValue(stage.Id, out var list) ? list : [];
            CollectQualificationAttentions(
                competition,
                stage,
                stages,
                matches,
                items,
                perimeSlotKeys,
                coalescedQualificationSlots,
                penaltiesByStage);
            CollectProgressionAttentions(stage, stages, matches, items);
            CupTreeReadSupport.CollectCupFormFeedAttentions(stage, matches, items);
        }

        if (stages.Count == 0) return new NeedsAttentionDto(competition.Id.Value, items);
        var structureView = StructureViewAssembler.Assemble(
            competition,
            stages,
            drawsByStage,
            penaltiesByStage,
            matchSummariesByStage: matchSummariesByStage,
            resolutionByStage: resolutionByStage);
        StructurePresentedAttentionCollector.Collect(structureView, items, coalescedQualificationSlots);

        return new NeedsAttentionDto(competition.Id.Value, items);
    }

    private static void CollectInsufficientParticipants(
        Competition competition,
        List<NeedsAttentionItemDto> items)
    {
        if (competition.Status is not (CompetitionStatus.Draft or CompetitionStatus.Ready))
        {
            return;
        }

        var activeCount = competition.Entries.Count(entry => entry.Status == EntryStatus.Active);
        var minimum = competition.Regulation.EntryRules.MinimumTeams;
        if (activeCount >= minimum)
        {
            return;
        }

        items.Add(
            new NeedsAttentionItemDto(
                SourceInsufficientParticipants,
                SeverityBlocking,
                "Competition",
                competition.Id.Value.ToString(),
                new Dictionary<string, string>
                {
                    ["activeCount"] = activeCount.ToString(CultureInfo.InvariantCulture),
                    ["minimumTeams"] = minimum.ToString(CultureInfo.InvariantCulture),
                    ["missingCount"] = (minimum - activeCount).ToString(
                        CultureInfo.InvariantCulture)
                }));
    }

    private static void CollectDrawNoSolutions(Stage stage, StageDraws draws, List<NeedsAttentionItemDto> items) =>
        items.AddRange(
            from draw in draws.Draws
            where draw.Status != DrawStatus.Cancelled
            where draw.Resolution.State == DrawResolutionState.NoSolution
            select new NeedsAttentionItemDto(
                SourceDrawNoSolution,
                SeverityBlocking,
                "Draw",
                draw.Id.Value.ToString(),
                new Dictionary<string, string> { ["stageId"] = stage.Id.Value.ToString() }));

    private static void CollectQualificationAttentions(
        Competition competition,
        Stage source,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<MatchAttentionSlice> matches,
        List<NeedsAttentionItemDto> items,
        HashSet<ResolutionPerimeSlotAttentionKey> perimeSlotKeys,
        List<NeedsAttentionItemDto> coalescedQualificationSlots,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var paths = source.Regulation.QualificationRules?.Paths;
        if (paths is null || paths.Count == 0)
        {
            return;
        }

        Standing? overall;
        Dictionary<GroupId, Standing> groups;
        try
        {
            overall = BuildOverall(source, matches, penaltiesByStage);
            groups = BuildGroups(source, matches, penaltiesByStage);
        }
        catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
        {
            return;
        }

        foreach (var path in paths)
        {
            Standing standing;
            try
            {
                standing = ResolveStanding(source, path, overall, groups, matches, penaltiesByStage);
            }
            catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
            {
                continue;
            }

            QualificationInstruction? instruction;
            try
            {
                instruction = QualificationApplier.Apply(path, standing);
            }
            catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
            {
                continue;
            }

            if (instruction is null)
            {
                continue;
            }

            var destination = stages.FirstOrDefault(stage => stage.Id.Equals(path.Destination.StageId));
            if (destination is null)
            {
                items.Add(QualificationPendingItem(
                    "Stage",
                    path.Destination.StageId.Value.ToString()));
                continue;
            }

            switch (DestinationSatisfaction.EvaluateQualification(
                        destination,
                        source.Id,
                        path,
                        instruction.EntryId))
            {
                case DestinationSatisfaction.Kind.Pending:
                    items.Add(QualificationPendingItem(
                        ResolveAttentionTargetType(path.Destination),
                        ResolveAttentionTargetId(destination, path.Destination)));
                    break;
                case DestinationSatisfaction.Kind.Conflict:
                    {
                        var targetId = ResolveAttentionTargetId(destination, path.Destination);
                        if (path.Destination.TargetsSlot
                            && destination.Status != StageStatus.Completed
                            && ResolutionPerimeSlotAttention.TryMatchQualificationConflict(
                                perimeSlotKeys,
                                destination,
                                path,
                                source.Id))
                        {
                            var slotKey = path.Destination.SlotKey!;
                            var actualEntryId = destination.FindSlot(slotKey)?.EntryId;
                            coalescedQualificationSlots.Add(
                                new NeedsAttentionItemDto(
                                    SourceResolutionPerime,
                                    SeverityWarning,
                                    "Slot",
                                    targetId,
                                    new Dictionary<string, string>
                                    {
                                        ["stageId"] = destination.Id.Value.ToString(),
                                        ["slotKey"] = slotKey,
                                        ["count"] = "1",
                                        [QualificationCoalescedParam] = bool.TrueString,
                                        ["expectedEntryName"] =
                                            ResolutionPerimeSlotAttention.EntryDisplayName(
                                                competition,
                                                instruction.EntryId),
                                        ["actualEntryName"] = actualEntryId is { } actualId
                                            ? ResolutionPerimeSlotAttention.EntryDisplayName(
                                                competition,
                                                actualId)
                                            : string.Empty
                                    }));
                            break;
                        }

                        items.Add(new NeedsAttentionItemDto(
                            SourceQualificationConflict,
                            SeverityBlocking,
                            ResolveAttentionTargetType(path.Destination),
                            targetId));
                        break;
                    }

                case DestinationSatisfaction.Kind.Satisfied:
                default:
                    break;
            }
        }
    }

    private static void CollectProgressionAttentions(
        Stage source,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<MatchAttentionSlice> matches,
        List<NeedsAttentionItemDto> items)
    {
        var paths = source.Regulation.ProgressionRules?.Paths;
        if (paths is null || paths.Count == 0)
        {
            return;
        }

        foreach (var pathGroup in paths.GroupBy(path => path.SourcePairKey))
        {
            var sourcePairKey = pathGroup.Key;
            var fixture = ResolveFixtureFromSourcePairKey(source, sourcePairKey);
            if (fixture is null)
            {
                // Pair defined but fixture not materialized yet — not ready for Apply.
                continue;
            }

            var fixtureId = fixture.Id;
            if (!AllLegsFinished(fixture, matches))
            {
                continue;
            }

            var round = source.Rounds.FirstOrDefault(candidate =>
                candidate.Fixtures.Any(fixtureCandidate => fixtureCandidate.Id.Equals(fixtureId)));
            if (round is null)
            {
                continue;
            }

            FixtureOutcome outcome;
            try
            {
                var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, matches);
                outcome = FixtureOutcomeResolver.Resolve(
                    Stage.ResolveEffectiveTieFormat(round, source.Regulation),
                    snapshot);
            }
            catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
            {
                continue;
            }

            foreach (var path in pathGroup)
            {
                ProgressionInstruction instruction;
                try
                {
                    instruction = ProgressionApplier.Apply(path, sourcePairKey, outcome);
                }
                catch (Exception exception) when (exception is DomainException or ApplicationFailureException)
                {
                    continue;
                }

                var destination = stages.FirstOrDefault(stage => stage.Id.Equals(path.Destination.StageId));
                if (destination is null)
                {
                    items.Add(new NeedsAttentionItemDto(
                        SourceProgressionPending,
                        SeverityBlocking,
                        "Fixture",
                        fixtureId.Value.ToString()));
                    continue;
                }

                switch (DestinationSatisfaction.EvaluateProgression(
                            destination,
                            source.Id,
                            path,
                            instruction.EntryId))
                {
                    case DestinationSatisfaction.Kind.Pending:
                        items.Add(new NeedsAttentionItemDto(
                            SourceProgressionPending,
                            SeverityBlocking,
                            ResolveAttentionTargetType(path.Destination),
                            ResolveAttentionTargetId(destination, path.Destination, fixtureId)));
                        break;
                    case DestinationSatisfaction.Kind.Conflict:
                        items.Add(new NeedsAttentionItemDto(
                            SourceProgressionConflict,
                            SeverityBlocking,
                            ResolveAttentionTargetType(path.Destination),
                            ResolveAttentionTargetId(destination, path.Destination, fixtureId)));
                        break;
                    case DestinationSatisfaction.Kind.Satisfied:
                    default:
                        break;
                }
            }
        }
    }

    /// <summary>
    /// Resolves the execution fixture for a structural SourcePairKey (Cup = PairKey).
    /// </summary>
    private static Fixture? ResolveFixtureFromSourcePairKey(Stage stage, PairKey sourcePairKey) =>
        stage.FindFixtureByBracketPairKey(sourcePairKey);

    private static string ResolveAttentionTargetType(PathDestination destination) =>
        destination.TargetsSlot
            ? "Slot"
            : destination.TargetsGroup
                ? "Group"
                : destination.TargetsForm
                    ? "Form"
                    : "Stage";

    private static string ResolveAttentionTargetId(
        Stage destination,
        PathDestination dest) =>
        dest.TargetsSlot
            ? $"{destination.Id.Value}:{dest.SlotKey}"
            : dest.TargetsGroup
                ? $"{destination.Id.Value}:{dest.GroupId!.Value.Value}"
                : destination.Id.Value.ToString();

    private static string ResolveAttentionTargetId(
        Stage destination,
        PathDestination dest,
        FixtureId fixtureId) =>
        dest.TargetsSlot
            ? $"{destination.Id.Value}:{dest.SlotKey}"
            : dest.TargetsGroup
                ? $"{destination.Id.Value}:{dest.GroupId!.Value.Value}"
                : dest.TargetsForm
                    ? destination.Id.Value.ToString()
                    : fixtureId.Value.ToString();

    private static bool AllLegsFinished(Fixture fixture, IReadOnlyList<MatchAttentionSlice> matches)
    {
        if (fixture.Attachments.Count == 0)
        {
            return false;
        }

        var byId = matches.ToDictionary(match => match.Id);
        foreach (var attachment in fixture.Attachments)
        {
            if (!byId.TryGetValue(attachment.MatchId, out var match)
                || match.Status != MatchStatus.Finished
                || match.Result is null)
            {
                return false;
            }
        }

        return true;
    }

    private static Standing BuildOverall(Stage source, IReadOnlyList<MatchAttentionSlice> matches, IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var participants = matches
            .Where(match => match is { Status: MatchStatus.Finished, Result: not null })
            .SelectMany(match => StandingMatchAssembler.StandingParticipantIds(match.HomeEntryId, match.AwayEntryId))
            .Distinct()
            .ToArray();
        return CalculateStanding.Execute(
            participants,
            matches,
            RequireStandingRules(source),
            CalculateStanding.ToStandingPenalties(penaltiesByStage, source.Id),
            StandingVenueFilter.All);
    }

    private static Dictionary<GroupId, Standing> BuildGroups(Stage source, IReadOnlyList<MatchAttentionSlice> matches, IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var result = new Dictionary<GroupId, Standing>();
        var rules = RequireStandingRules(source);
        foreach (var group in source.Groups)
        {
            result[group.Id] = CalculateStanding.Execute(
                group.EntryIds,
                matches,
                rules,
                CalculateStanding.ToStandingPenalties(penaltiesByStage, source.Id),
                StandingVenueFilter.All);
        }

        return result;
    }

    private static StandingRules RequireStandingRules(Stage source) =>
        source.Regulation.StandingRules
        ?? throw new ApplicationFailureException(
            "Standing rules are required for qualification attention evaluation.",
            ApplicationErrorCodes.StandingRulesRequired);

    private static Standing ResolveStanding(
        Stage sourceStage,
        QualificationPath path,
        Standing? overallStanding,
        Dictionary<GroupId, Standing> groupStandings,
        IReadOnlyList<MatchAttentionSlice> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (path.Source.Scope == RankingScope.AcrossGroups)
        {
            var position = path.Source.AcrossGroupsPosition
                           ?? throw new InvalidOperationException("AcrossGroups position missing.");
            return CrossGroupStandingAssembler.BuildFromAttentionSlices(
                sourceStage.Groups,
                groupStandings,
                position,
                matches,
                RequireStandingRules(sourceStage),
                CalculateStanding.ToStandingPenalties(penaltiesByStage, sourceStage.Id));
        }

        if (path.Source.GroupId is null && path.Source.Scope != RankingScope.Group)
            return overallStanding ?? throw new InvalidOperationException("Overall standing missing.");
        var groupId = path.Source.GroupId
                      ?? throw new InvalidOperationException("Group id missing.");
        return groupStandings[groupId];
    }

    private static NeedsAttentionItemDto QualificationPendingItem(
        string? targetType,
        string? targetId) =>
        new(
            SourceQualificationPending,
            SeverityBlocking,
            targetType,
            targetId,
            Problem: OrganizerProblemSemanticsResolver.TryFromAttentionSource(SourceQualificationPending));

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> ToMatchSummaryRowsByStage(
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>> matchesByStage) =>
        matchesByStage.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<MatchSummaryRow>)[
                .. pair.Value.Select(match => new MatchSummaryRow(
                    match.Id,
                    match.StageId,
                    match.Status,
                    match.HomeEntryId,
                    match.AwayEntryId,
                    match.Result))
            ]);
}
