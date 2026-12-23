// -----------------------------------------------------------------------
// <copyright file="ScheduleOrderConstraints.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Translates the sporting order of a stage into generation constraints.
/// </summary>
/// <remarks>
/// Two targets are linked by a precedence. A match that keeps its placement bounds the start window of the targets
/// ordered before or after it, so that it constrains them even when it lies outside the horizon.
/// </remarks>
internal static class ScheduleOrderConstraints
{
    /// <summary>
    /// Builds the constraints.
    /// </summary>
    /// <param name="stage">Stage owning the attachments.</param>
    /// <param name="targets">Matches being generated.</param>
    /// <param name="placements">Current placements that count in the calendar.</param>
    /// <param name="horizon">Scheduling horizon.</param>
    /// <param name="duration">Duration used for every match.</param>
    /// <returns>
    /// The targets in sporting order, the precedences between them, the start window of each bounded target, and
    /// whether every bounded target still has room.
    /// </returns>
    public static (
        IReadOnlyList<MatchId> Targets,
        IReadOnlyList<Precedence> Precedences,
        IReadOnlyDictionary<MatchId, TimeWindow> Windows,
        bool IsFeasible) Build(
            Stage stage,
            IReadOnlyList<MatchId> targets,
            IReadOnlyList<MatchPlacement> placements,
            Horizon horizon,
            TimeSpan duration)
    {
        var targetSet = targets.ToHashSet();
        var kept = placements.Where(p => !targetSet.Contains(p.MatchId)).ToDictionary(p => p.MatchId, p => p.Start);
        var precedences = new HashSet<Precedence>();
        var earliest = new Dictionary<MatchId, DateTimeOffset>();
        var latestEnd = new Dictionary<MatchId, DateTimeOffset>();

        foreach (var sequence in StageMatchOrder.Sequences(stage))
        {
            IReadOnlyList<MatchId> previous = [];
            var after = horizon.Start;
            foreach (var step in sequence)
            {
                var current = step.Where(targetSet.Contains).ToArray();
                foreach (var target in current)
                {
                    if (after > earliest.GetValueOrDefault(target, horizon.Start))
                    {
                        earliest[target] = after;
                    }

                    precedences.UnionWith(previous.Select(before => new Precedence(before, target, 0)));
                }

                previous = current.Length > 0 ? current : previous;
                after = step.Where(kept.ContainsKey).Select(id => kept[id] + duration).Append(after).Max();
            }

            var before = horizon.End;
            foreach (var step in sequence.Reverse())
            {
                foreach (var target in step.Where(targetSet.Contains))
                {
                    if (before < latestEnd.GetValueOrDefault(target, horizon.End))
                    {
                        latestEnd[target] = before;
                    }
                }

                before = step.Where(kept.ContainsKey).Select(id => kept[id]).Append(before).Min();
            }
        }

        var windows = new Dictionary<MatchId, TimeWindow>();
        var isFeasible = true;
        foreach (var target in earliest.Keys.Union(latestEnd.Keys))
        {
            var start = earliest.GetValueOrDefault(target, horizon.Start);
            var end = latestEnd.GetValueOrDefault(target, horizon.End);
            if (end - start < duration)
            {
                isFeasible = false;
            }
            else
            {
                windows.Add(target, new TimeWindow(start, end));
            }
        }

        var positions = StageMatchOrder.Positions(stage);
        return (
            [.. targets.OrderBy(id => positions.GetValueOrDefault(id))],
            [.. precedences],
            windows,
            isFeasible);
    }
}
