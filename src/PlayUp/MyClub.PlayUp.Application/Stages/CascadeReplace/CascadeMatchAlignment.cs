// -----------------------------------------------------------------------
// <copyright file="CascadeMatchAlignment.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Collects the entry each match side of one stage must show after the replacements, then writes them together.
/// Participants are read before any write, so two teams can exchange sides.
/// A null side is filled. A known side that differs is replaced.
/// A finished match is returned to not played before a side changes.
/// </summary>
internal sealed class CascadeMatchAlignment
{
    private readonly Stage _stage;
    private readonly IReadOnlyList<Match> _matches;
    private readonly Dictionary<(MatchId Match, Side Side), EntryId> _targets = [];

    public CascadeMatchAlignment(Stage stage, IReadOnlyList<Match> matches)
    {
        _stage = stage;
        _matches = [.. matches.Where(match => match.StageId.Equals(stage.Id))];
    }

    public bool HasMatchFor(EntryId entryId) =>
        _matches.Any(match => Nullable.Equals(match.HomeEntryId, entryId) || Nullable.Equals(match.AwayEntryId, entryId));

    /// <summary>
    /// Points the sides attached to a case at its new occupant.
    /// </summary>
    public void TargetSlot(SlotKey slotKey, EntryId entryId)
    {
        var byId = _matches.ToDictionary(match => match.Id);
        foreach (var fixture in _stage.Rounds.SelectMany(round => round.Fixtures))
        {
            var onA = string.Equals(fixture.SlotAKey, slotKey.Value, StringComparison.Ordinal);
            var onB = string.Equals(fixture.SlotBKey, slotKey.Value, StringComparison.Ordinal);
            if (!onA && !onB)
            {
                continue;
            }

            foreach (var attachment in fixture.Attachments)
            {
                if (byId.ContainsKey(attachment.MatchId))
                {
                    _targets[(attachment.MatchId, SideFor(attachment.LegIndex, onA))] = entryId;
                }
            }
        }
    }

    /// <summary>
    /// Hands the sides of each leaving entry to its successor, on the matches accepted by <paramref name="scope" />.
    /// A side already targeted by a case keeps that target.
    /// </summary>
    public void TargetSuccessors(IReadOnlyDictionary<EntryId, EntryId> successors, Func<Match, bool> scope)
    {
        foreach (var match in _matches.Where(scope))
        {
            if (match.HomeEntryId is { } home && successors.TryGetValue(home, out var nextHome))
            {
                _targets.TryAdd((match.Id, Side.Home), nextHome);
            }

            if (match.AwayEntryId is { } away && successors.TryGetValue(away, out var nextAway))
            {
                _targets.TryAdd((match.Id, Side.Away), nextAway);
            }
        }
    }

    public void Apply(IClock clock, ICollection<CascadePlayedMatch> played)
    {
        foreach (var match in _matches)
        {
            var changes = new List<(Side Side, EntryId EntryId)>(2);
            foreach (var side in new[] { Side.Home, Side.Away })
            {
                if (_targets.TryGetValue((match.Id, side), out var target)
                    && !Nullable.Equals(EntryOn(match, side), target))
                {
                    changes.Add((side, target));
                }
            }

            if (changes.Count > 0)
            {
                Write(match, changes, clock, played);
            }
        }
    }

    private static void Write(
        Match match,
        List<(Side Side, EntryId EntryId)> changes,
        IClock clock,
        ICollection<CascadePlayedMatch> played)
    {
        switch (match.Status)
        {
            case MatchStatus.Live:
                throw new ApplicationFailureException(
                    $"Match '{match.Id}' is live and cannot change participant.",
                    ApplicationErrorCodes.CascadeReplaceLiveBlocked);
            case MatchStatus.Finished:
                {
                    if (played.All(row => row.MatchId != match.Id.Value))
                    {
                        played.Add(new CascadePlayedMatch(
                            match.Id.Value,
                            match.StageId.Value,
                            match.HomeEntryId?.Value,
                            match.AwayEntryId?.Value));
                    }

                    match.InvalidateFinishedResult(clock);
                    break;
                }
        }

        // An entry moving to the other side cannot be written while it still holds its former side.
        var crossing = changes.Any(change => Nullable.Equals(EntryOn(match, Opposite(change.Side)), change.EntryId));
        if (crossing)
        {
            foreach (var (side, _) in changes)
            {
                match.UnresolveParticipant(side, clock);
            }
        }

        foreach (var (side, entryId) in changes)
        {
            if (EntryOn(match, side) is null)
            {
                match.ResolveParticipant(side, entryId, clock);
            }
            else
            {
                match.ReplaceParticipant(side, entryId, clock);
            }
        }
    }

    private static EntryId? EntryOn(Match match, Side side) =>
        side == Side.Home ? match.HomeEntryId : match.AwayEntryId;

    private static Side Opposite(Side side) => side == Side.Home ? Side.Away : Side.Home;

    /// <summary>
    /// Leg 1 keeps SlotA as home. Leg 2 mirrors home and away.
    /// </summary>
    private static Side SideFor(int legIndex, bool slotA) =>
        legIndex == 2
            ? slotA ? Side.Away : Side.Home
            : slotA
                ? Side.Home
                : Side.Away;
}
