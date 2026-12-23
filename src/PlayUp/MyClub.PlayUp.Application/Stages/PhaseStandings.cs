// -----------------------------------------------------------------------
// <copyright file="PhaseStandings.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Standings of one phase, shared by commands and reads.
/// Only the teams of the phase are ranked. The full tables keep withdrawn teams;
/// the tables used to select qualified teams leave them out, so the next eligible team moves up.
/// </summary>
/// <remarks>
/// Tables are computed on first use. An instance reflects the aggregates it was built from
/// and must not be kept across a mutation.
/// </remarks>
public sealed class PhaseStandings
{
    private readonly Dictionary<int, Standing> _across = [];
    private readonly Dictionary<GroupId, Standing> _groups = [];
    private readonly IReadOnlyList<StandingMatch> _matches;
    private readonly IReadOnlyList<StandingPenalty> _penalties;
    private readonly StandingRules _rules;
    private readonly Stage _stage;
    private readonly HashSet<EntryId> _withdrawn;
    private Standing? _overall;

    private PhaseStandings(
        Competition? competition,
        Stage stage,
        IReadOnlyList<StandingMatch> matches,
        IEnumerable<(EntryId? Home, EntryId? Away)> matchSides,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        _stage = stage;
        _matches = matches;
        _rules = stage.Regulation.StandingRules
                 ?? throw new ApplicationFailureException(
                     "Standing rules are required to calculate qualification standings.",
                     ApplicationErrorCodes.StandingRulesRequired);
        _penalties = CalculateStanding.ToStandingPenalties(penaltiesByStage, stage.Id);
        ParticipantIds = ResolveParticipants(stage, matchSides);
        _withdrawn =
        [
            .. (competition?.Entries ?? [])
                .Where(entry => entry.Status == EntryStatus.Withdrawn && ParticipantIds.Contains(entry.Id))
                .Select(entry => entry.Id)
        ];
    }

    private static bool IsGroupScoped(QualificationPath path) =>
        path.Source.GroupId is not null || path.Source.Scope == RankingScope.Group;

    // Group members, else the phase composition. Phases holding neither fall back to their match sides.
    private static EntryId[] ResolveParticipants(
        Stage stage,
        IEnumerable<(EntryId? Home, EntryId? Away)> matchSides)
    {
        EntryId[] grouped = [.. stage.Groups.SelectMany(group => group.EntryIds).Distinct()];
        if (grouped.Length > 0)
        {
            return grouped;
        }

        if (stage.CompositionEntries.Count > 0)
        {
            return [.. stage.CompositionEntries.Select(entry => entry.EntryId).Distinct()];
        }

        return
        [
            .. matchSides
                .SelectMany(sides => StandingMatchAssembler.StandingParticipantIds(sides.Home, sides.Away))
                .Distinct()
        ];
    }

    /// <summary>Gets the teams of the phase, withdrawn teams included.</summary>
    public IReadOnlyList<EntryId> ParticipantIds { get; }

    /// <summary>Gets a value indicating whether at least one match counts in the standings.</summary>
    public bool HasPlayedMatches => _matches.Count > 0;

    /// <summary>Gets a value indicating whether a team of the phase has withdrawn.</summary>
    public bool HasWithdrawnParticipant => _withdrawn.Count > 0;

    /// <summary>Builds the standings of <paramref name="stage"/> from its matches.</summary>
    public static PhaseStandings From(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(matches);
        return new PhaseStandings(
            competition,
            stage,
            StandingMatchAssembler.Assemble(matches),
            matches.Select(match => (match.HomeEntryId, match.AwayEntryId)),
            penaltiesByStage);
    }

    /// <summary>Builds the standings of <paramref name="stage"/> from its match summary rows.</summary>
    public static PhaseStandings From(
        Competition competition,
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(matches);
        return new PhaseStandings(
            competition,
            stage,
            StandingMatchAssembler.Assemble(matches),
            matches.Select(match => (match.HomeEntryId, match.AwayEntryId)),
            penaltiesByStage);
    }

    /// <summary>Builds the standings of <paramref name="stage"/> from attention match slices.</summary>
    /// <remarks>Without a <paramref name="competition"/> no withdrawal is known: every team stays selectable.</remarks>
    public static PhaseStandings From(
        Competition? competition,
        Stage stage,
        IReadOnlyList<MatchAttentionSlice> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(matches);
        return new PhaseStandings(
            competition,
            stage,
            StandingMatchAssembler.Assemble(matches),
            matches.Select(match => (match.HomeEntryId, match.AwayEntryId)),
            penaltiesByStage);
    }

    /// <summary>Full ranking of every team of the phase.</summary>
    public Standing Overall() => _overall ??= Calculate(ParticipantIds);

    /// <summary>Full ranking of one group.</summary>
    public Standing Group(GroupId groupId)
    {
        if (_groups.TryGetValue(groupId, out var standing))
        {
            return standing;
        }

        var group = _stage.FindGroup(groupId)
                    ?? throw new ApplicationFailureException(
                        $"Qualification path references group '{groupId}' which was not found on stage '{_stage.Id}'.",
                        ApplicationErrorCodes.QualificationGroupNotFound);
        return _groups[groupId] = Calculate(group.EntryIds);
    }

    /// <summary>The tables the qualification paths of the phase select from.</summary>
    public (Standing? Overall, IReadOnlyDictionary<GroupId, Standing> Groups) ForQualification()
    {
        var paths = _stage.Regulation.QualificationRules?.Paths ?? [];
        var needsOverall = paths.Any(path =>
            path.Source.Scope != RankingScope.AcrossGroups && !IsGroupScoped(path));
        var needsGroups = paths.Any(path =>
            IsGroupScoped(path) || path.Source.Scope == RankingScope.AcrossGroups);

        var groups = new Dictionary<GroupId, Standing>();
        if (needsGroups)
        {
            foreach (var group in _stage.Groups)
            {
                groups[group.Id] = Eligible(Group(group.Id));
            }
        }

        return (needsOverall ? Eligible(Overall()) : null, groups);
    }

    /// <summary>The table <paramref name="path"/> selects its team from.</summary>
    public Standing Resolve(QualificationPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Source.Scope == RankingScope.AcrossGroups)
        {
            return ResolveAcrossGroups(path);
        }

        if (!IsGroupScoped(path))
        {
            return Eligible(Overall());
        }

        var groupId = path.Source.GroupId
                      ?? throw new ApplicationFailureException(
                          "Group-scoped qualification path is missing a group identity.",
                          ApplicationErrorCodes.QualificationGroupNotFound);
        return Eligible(Group(groupId));
    }

    /// <summary>
    /// The team <paramref name="path"/> would select had nobody withdrawn, or <see langword="null"/>.
    /// </summary>
    public EntryId? SelectIgnoringWithdrawals(QualificationPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Standing full;
        if (path.Source.Scope == RankingScope.AcrossGroups)
        {
            if (path.Source.AcrossGroupsPosition is not { } position || !HasCandidate(position, Group))
            {
                return null;
            }

            full = CrossGroupStandingAssembler.BuildFromStandingMatches(
                _stage.Groups,
                _stage.Groups.ToDictionary(group => group.Id, group => Group(group.Id)),
                position,
                _matches,
                _rules,
                _penalties);
        }
        else if (!IsGroupScoped(path))
        {
            full = Overall();
        }
        else if (path.Source.GroupId is { } groupId)
        {
            full = Group(groupId);
        }
        else
        {
            return null;
        }

        var selected = QualificationApplier.SelectEntries(full, path.Selection);
        return selected.Count == 1 ? selected[0] : null;
    }

    /// <summary>
    /// Entries the selection of <paramref name="path"/> looks at, withdrawn teams included.
    /// </summary>
    public IEnumerable<EntryId> ConsultedEntries(QualificationPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.Source.Scope == RankingScope.AcrossGroups
            ? _stage.Groups.SelectMany(group => group.EntryIds)
            : IsGroupScoped(path) && path.Source.GroupId is { } groupId
                ? Group(groupId).Rows.Select(row => row.EntryId)
                : Overall().Rows.Select(row => row.EntryId);
    }

    /// <summary>
    /// Orders of the paths that select nobody only because of withdrawals.
    /// </summary>
    public IReadOnlySet<int> VacatedPathOrders() =>
        (_stage.Regulation.QualificationRules?.Paths ?? [])
        .Where(IsVacatedByWithdrawal)
        .Select(path => path.Order)
        .ToHashSet();

    private bool IsVacatedByWithdrawal(QualificationPath path)
    {
        if (!HasWithdrawnParticipant)
        {
            return false;
        }

        if (path.Source.Scope == RankingScope.AcrossGroups)
        {
            if (path.Source.AcrossGroupsPosition is not { } position
                || !HasCandidate(position, Group))
            {
                return false;
            }

            return !HasCandidate(position, groupId => Eligible(Group(groupId)))
                   || QualificationApplier.SelectEntries(ResolveAcrossGroups(path), path.Selection).Count == 0;
        }

        Standing full;
        if (!IsGroupScoped(path))
        {
            full = Overall();
        }
        else if (path.Source.GroupId is { } groupId && _stage.FindGroup(groupId) is not null)
        {
            full = Group(groupId);
        }
        else
        {
            return false;
        }

        return QualificationApplier.SelectEntries(full, path.Selection).Count > 0
               && QualificationApplier.SelectEntries(Eligible(full), path.Selection).Count == 0;
    }

    private bool HasCandidate(int position, Func<GroupId, Standing> table) =>
        _stage.Groups.Any(group => group.Capacity >= position && table(group.Id).EntryAt(position) is not null);

    private Standing ResolveAcrossGroups(QualificationPath path)
    {
        var position = path.Source.AcrossGroupsPosition
                       ?? throw new ApplicationFailureException(
                           "Across-groups qualification path is missing a position.",
                           ApplicationErrorCodes.QualificationCandidatesEmpty);
        if (_across.TryGetValue(position, out var standing))
        {
            return standing;
        }

        var groups = _stage.Groups.ToDictionary(group => group.Id, group => Eligible(Group(group.Id)));
        return _across[position] = CrossGroupStandingAssembler.BuildFromStandingMatches(
            _stage.Groups,
            groups,
            position,
            _matches,
            _rules,
            _penalties);
    }

    private Standing Eligible(Standing standing) => standing.Without(_withdrawn);

    private Standing Calculate(IReadOnlyList<EntryId> participants) =>
        StandingCalculator.Calculate(participants, _matches, _rules, StandingVenueFilter.All, _penalties);
}
