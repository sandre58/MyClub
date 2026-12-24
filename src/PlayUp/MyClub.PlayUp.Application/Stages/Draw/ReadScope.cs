// -----------------------------------------------------------------------
// <copyright file="ReadScope.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Shares the standings of each phase while one read is assembled.
/// </summary>
/// <remarks>
/// Only read assemblers open a scope: nothing is mutated while it is open. A nested
/// <see cref="Open"/> joins the current scope, which ends with its outermost owner.
/// Outside a scope, every <see cref="PhaseStandings"/> computes its own tables.
/// </remarks>
internal sealed class ReadScope : IDisposable
{
    private static readonly AsyncLocal<ReadScope?> Ambient = new();

    private readonly List<PhaseStandingTables> _tables = [];
    private int _depth;

    private ReadScope()
    {
    }

    public static ReadScope? Current => Ambient.Value;

    /// <summary>Gets the number of tables computed in this scope.</summary>
    public int StandingComputations { get; private set; }

    /// <summary>Gets the number of structure views built in this scope.</summary>
    public int StructureViewBuilds { get; private set; }

    public static ReadScope Open()
    {
        var scope = Ambient.Value ??= new ReadScope();
        scope._depth++;
        return scope;
    }

    /// <summary>
    /// The full table of <paramref name="participantIds"/>, shared when a scope is open.
    /// </summary>
    public static Standing Table(
        Stage stage,
        IReadOnlyList<StandingMatch> matches,
        StandingRules rules,
        IReadOnlyList<StandingPenalty> penalties,
        IReadOnlyList<EntryId> participantIds) =>
        (Current?.Tables(stage, matches, rules, penalties, participantIds)
         ?? new PhaseStandingTables(stage, matches, rules, penalties, participantIds, null)).Overall();

    public void CountStandingComputation() => StandingComputations++;

    public void CountStructureViewBuild() => StructureViewBuilds++;

    // Matched on content: callers project the same matches into their own lists.
    public PhaseStandingTables Tables(
        Stage stage,
        IReadOnlyList<StandingMatch> matches,
        StandingRules rules,
        IReadOnlyList<StandingPenalty> penalties,
        IReadOnlyList<EntryId> participantIds)
    {
        var tables = _tables.Find(candidate =>
            ReferenceEquals(candidate.Stage, stage)
            && candidate.ParticipantIds.SequenceEqual(participantIds)
            && candidate.Matches.SequenceEqual(matches)
            && candidate.Penalties.SequenceEqual(penalties));
        if (tables is null)
        {
            tables = new PhaseStandingTables(stage, matches, rules, penalties, participantIds, this);
            _tables.Add(tables);
        }

        return tables;
    }

    public void Dispose()
    {
        if (--_depth == 0)
        {
            Ambient.Value = null;
        }
    }
}
