// -----------------------------------------------------------------------
// <copyright file="PhaseStandingTables.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// The full tables of one phase for one set of matches, computed on first use.
/// </summary>
internal sealed class PhaseStandingTables(
    Stage stage,
    IReadOnlyList<StandingMatch> matches,
    StandingRules rules,
    IReadOnlyList<StandingPenalty> penalties,
    IReadOnlyList<EntryId> participantIds,
    ReadScope? scope)
{
    private readonly Dictionary<GroupId, Standing> _groups = [];
    private Standing? _overall;

    public Stage Stage => stage;

    public IReadOnlyList<StandingMatch> Matches => matches;

    public IReadOnlyList<StandingPenalty> Penalties => penalties;

    public IReadOnlyList<EntryId> ParticipantIds => participantIds;

    public Standing Overall() => _overall ??= Calculate(participantIds);

    public Standing Group(Group group) =>
        _groups.TryGetValue(group.Id, out var standing) ? standing : _groups[group.Id] = Calculate(group.EntryIds);

    private Standing Calculate(IReadOnlyList<EntryId> participants)
    {
        scope?.CountStandingComputation();
        return StandingCalculator.Calculate(
            participants,
            matches,
            rules,
            StandingVenueFilter.All,
            penalties,
            [.. stage.SwissByeHistory.Select(bye => bye.EntryId)]);
    }
}
