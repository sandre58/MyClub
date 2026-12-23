// -----------------------------------------------------------------------
// <copyright file="StageSchedule.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Calendar schedule of one stage: materialized placements (one per attached <see cref="MatchId"/>).
/// Owned by the schedule aggregate, not by <see cref="Stage"/>; keyed by the stage identity.
/// </summary>
public sealed class StageSchedule : AggregateRoot<StageId>
{
    private readonly List<MatchPlacement> _placements = [];
    private Dictionary<MatchId, MatchPlacement>? _placementByMatchId;

    /// <summary>
    /// Initializes a new instance of the <see cref="StageSchedule"/> class (empty schedule).
    /// </summary>
    /// <param name="id">The owning stage identity.</param>
    public StageSchedule(StageId id)
        : base(id)
    {
    }

    /// <summary>
    /// Gets the materialized calendar placements (one per attached match).
    /// </summary>
    public IReadOnlyList<MatchPlacement> Placements => _placements.AsReadOnly();

    /// <summary>
    /// Materializes calendar placements from a successful schedule resolution.
    /// Prefights all invariants, then upserts <paramref name="targets" /> atomically.
    /// Placements outside <paramref name="targets" /> (Fixed) are left unchanged;
    /// if present in <paramref name="placements" /> they must match the current schedule state.
    /// Idempotent when the same target placements are reapplied.
    /// Does not re-run scheduling constraints (authority remains <c>ScheduleGenerator</c>).
    /// </summary>
    /// <param name="placements">Assignments from a Success schedule (typically Fixed ∪ Targets).</param>
    /// <param name="targets">Match identities authorized for write/replace.</param>
    /// <param name="attachedMatchIds">Match identities currently attached to the owning stage.</param>
    public void ApplyMatchPlacements(
        IReadOnlyList<MatchPlacement> placements,
        IReadOnlyList<MatchId> targets,
        IReadOnlySet<MatchId> attachedMatchIds)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(attachedMatchIds);

        if (targets.Distinct().Count() != targets.Count)
        {
            throw new DomainException(
                "Target match identities cannot contain duplicates.",
                StageErrorCodes.MatchPlacementInvalid);
        }

        if (placements.Select(p => p.MatchId).Distinct().Count() != placements.Count)
        {
            throw new DomainException(
                "Schedule placements must have unique match identities.",
                StageErrorCodes.MatchPlacementInvalid);
        }

        var byMatchId = placements.ToDictionary(p => p.MatchId);
        var targetSet = targets.ToHashSet();

        foreach (var targetId in targets)
        {
            if (!byMatchId.ContainsKey(targetId))
            {
                throw new DomainException(
                    $"Target match '{targetId}' is missing from the schedule placements.",
                    StageErrorCodes.MatchPlacementInvalid);
            }

            if (!attachedMatchIds.Contains(targetId))
            {
                throw new DomainException(
                    $"Match '{targetId}' is not attached to this stage.",
                    StageErrorCodes.MatchPlacementInvalid);
            }
        }

        foreach (var placement in placements)
        {
            if (targetSet.Contains(placement.MatchId))
            {
                continue;
            }

            // Fixed claim inside the schedule payload.
            if (!attachedMatchIds.Contains(placement.MatchId))
            {
                throw new DomainException(
                    $"Fixed match '{placement.MatchId}' is not attached to this stage.",
                    StageErrorCodes.MatchPlacementInvalid);
            }

            var current = FindMatchPlacement(placement.MatchId);
            if (current is null
                || current.Start != placement.Start
                || !current.ResourceId.Equals(placement.ResourceId))
            {
                throw new DomainException(
                    $"Fixed placement for match '{placement.MatchId}' diverges from the schedule.",
                    StageErrorCodes.MatchPlacementInvalid);
            }
        }

        foreach (var targetId in targets)
        {
            UpsertMatchPlacement(byMatchId[targetId]);
        }
    }

    /// <summary>
    /// Tries to get the materialized placement for a match.
    /// </summary>
    /// <param name="matchId">The match identity.</param>
    /// <param name="placement">The placement when found.</param>
    /// <returns><see langword="true"/> when the match has a placement.</returns>
    public bool TryGetMatchPlacement(MatchId matchId, [NotNullWhen(true)] out MatchPlacement? placement)
    {
        var found = FindMatchPlacement(matchId);
        if (found is null)
        {
            placement = null;
            return false;
        }

        placement = found;
        return true;
    }

    /// <summary>
    /// Drops the placements of the given matches (detach, fixture removal, Swiss round removal).
    /// Matches without a placement are ignored.
    /// </summary>
    /// <param name="matchIds">Match identities whose placement must be cleared.</param>
    public void ClearMatchPlacements(IEnumerable<MatchId> matchIds)
    {
        ArgumentNullException.ThrowIfNull(matchIds);

        var changed = false;
        foreach (var matchId in matchIds)
        {
            var index = _placements.FindIndex(p => p.MatchId.Equals(matchId));
            if (index < 0)
            {
                continue;
            }

            _placements.RemoveAt(index);
            changed = true;
        }

        if (changed)
        {
            _placementByMatchId = null;
        }
    }

    private MatchPlacement? FindMatchPlacement(MatchId matchId)
    {
        _placementByMatchId ??= BuildIndex();
        return _placementByMatchId.TryGetValue(matchId, out var placement) ? placement : null;
    }

    private void UpsertMatchPlacement(MatchPlacement placement)
    {
        var index = _placements.FindIndex(p => p.MatchId.Equals(placement.MatchId));
        if (index < 0)
        {
            _placements.Add(placement);
        }
        else
        {
            _placements[index] = placement;
        }

        _placementByMatchId = null;
    }

    private Dictionary<MatchId, MatchPlacement> BuildIndex()
    {
        var map = new Dictionary<MatchId, MatchPlacement>(_placements.Count);
        foreach (var placement in _placements)
        {
            map[placement.MatchId] = placement;
        }

        return map;
    }
}
