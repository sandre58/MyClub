// -----------------------------------------------------------------------
// <copyright file="Stage.Rounds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Adds a round to the stage; the round TieFormat stays <see langword="null"/> until explicitly set.
    /// </summary>
    /// <param name="name">The round name.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created round.</returns>
    public Round AddRound(string name, IClock clock) =>
        AddRound(name, tieFormat: null, clock);

    /// <summary>
    /// Adds a round with an explicit tie format (or <see langword="null"/> to inherit the stage default).
    /// </summary>
    /// <param name="name">The round name.</param>
    /// <param name="tieFormat">The tie format to materialize, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created round.</returns>
    public Round AddRound(string name, TieFormat? tieFormat, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        EnsureCanAddRound();

        var round = new Round(RoundId.New(), name, tieFormat?.Copy());
        _rounds.Add(round);

        // Becoming knockout: standing capacity is removed with the topology change.
        if (Regulation.StandingRules is not null)
        {
            Regulation = Regulation.WithStandingRules(null);
            Raise(new StageRegulationReplaced(Id, clock));
        }

        EnsureStandingRulesInvariant();
        Raise(new StageRoundAdded(Id, round.Id, clock));
        return round;
    }

    /// <summary>
    /// Replaces the tie format of a round. Draft always when structure is mutable; Ready only
    /// when there is no effective change (see <see cref="EnsureTieFormatMutationAllowed"/>).
    /// The Application layer refuses Ready stages with attached matches via
    /// <c>Application.TieFormatFrozenByMatches</c>.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <param name="tieFormat">The new tie format, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceRoundTieFormat(RoundId roundId, TieFormat? tieFormat, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);

        EnsureTieFormatMutationAllowed(
            replaceDefault: false,
            defaultTieFormat: null,
            roundEdits: new Dictionary<RoundId, TieFormat?> { [roundId] = tieFormat });

        round.ReplaceTieFormat(tieFormat?.Copy());
        Raise(new StageRoundTieFormatReplaced(Id, roundId, clock));
    }

    private bool AllEffectiveTieFormatsUnchanged(
        bool replaceDefault,
        TieFormat? replacementDefault,
        IReadOnlyDictionary<RoundId, TieFormat?> roundEdits)
    {
        var regulationAfter = replaceDefault
            ? Regulation.WithTieFormat(replacementDefault)
            : Regulation;

        if (!Equals(ResolveEffectiveDefault(Regulation), ResolveEffectiveDefault(regulationAfter)))
        {
            return false;
        }

        foreach (var round in _rounds)
        {
            var before = ResolveEffectiveTieFormat(round, Regulation);
            TieFormat after;
            if (roundEdits.TryGetValue(round.Id, out var edited))
            {
                var stageDefault = replaceDefault
                    ? ResolveEffectiveDefault(regulationAfter)
                    : ResolveEffectiveDefault(Regulation);
                after = TieFormat.ResolveEffective(edited, stageDefault);
            }
            else
            {
                after = ResolveEffectiveTieFormat(round, regulationAfter);
            }

            if (!Equals(before, after))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Removes a round from the stage.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveRound(RoundId roundId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);

        _rounds.Remove(round);
        Raise(new StageRoundRemoved(Id, roundId, clock));
    }

    /// <summary>
    /// Renames a round. No-op when the normalized name is unchanged.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <param name="name">The new name.</param>
    public void RenameRound(RoundId roundId, string name)
    {
        EnsureStructureMutable();

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);
        round.Rename(name);
    }

    /// <summary>
    /// Arranges rounds in the given order. No-op when the order is unchanged.
    /// </summary>
    /// <param name="orderedRoundIds">A permutation of current round identities.</param>
    public void ArrangeRounds(IReadOnlyList<RoundId> orderedRoundIds)
    {
        ArgumentNullException.ThrowIfNull(orderedRoundIds);
        EnsureStructureMutable();
        EnsurePermutation(orderedRoundIds, _rounds.ConvertAll(r => r.Id));

        if (_rounds.Select(r => r.Id).SequenceEqual(orderedRoundIds))
        {
            return;
        }

        var map = _rounds.ToDictionary(r => r.Id);
        _rounds.Clear();
        foreach (var id in orderedRoundIds)
        {
            _rounds.Add(map[id]);
        }
    }

    /// <summary>
    /// Adds a matchday to the stage.
    /// </summary>
    /// <param name="number">The 1-based matchday number.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created matchday.</returns>
    public Matchday AddMatchday(int number, IClock clock) =>
        AddMatchdayInternal(number, clock, forMatchProduction: false);

    /// <summary>
    /// Adds a matchday while materializing matches (Ready or Draft). Not for structure authoring.
    /// </summary>
    /// <param name="number">The 1-based matchday number.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created matchday.</returns>
    public Matchday AddMatchdayForMatchProduction(int number, IClock clock) =>
        AddMatchdayInternal(number, clock, forMatchProduction: true);

    private Matchday AddMatchdayInternal(int number, IClock clock, bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionAddAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        EnsureCanAddMatchday();

        var matchday = new Matchday(MatchdayId.New(), number);
        _matchdays.Add(matchday);
        Raise(new StageMatchdayAdded(Id, matchday.Id, clock));
        return matchday;
    }

    /// <summary>
    /// Removes a matchday from the stage.
    /// </summary>
    /// <param name="matchdayId">The matchday identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveMatchday(MatchdayId matchdayId, IClock clock) =>
        RemoveMatchdayInternal(matchdayId, clock, forMatchProduction: false);

    /// <summary>
    /// Removes a matchday while dematerializing matches (Ready or Draft).
    /// </summary>
    public void RemoveMatchdayForMatchProduction(MatchdayId matchdayId, IClock clock) =>
        RemoveMatchdayInternal(matchdayId, clock, forMatchProduction: true);

    private void RemoveMatchdayInternal(MatchdayId matchdayId, IClock clock, bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionRemoveAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var matchday = _matchdays.FirstOrDefault(m => m.Id.Equals(matchdayId))
                       ?? throw new DomainException(
                           $"Matchday '{matchdayId}' was not found.",
                           StageErrorCodes.MatchdayNotFound);

        _matchdays.Remove(matchday);
        Raise(new StageMatchdayRemoved(Id, matchdayId, clock));
    }

    /// <summary>
    /// Arranges matchdays in the given order. No-op when the order is unchanged.
    /// </summary>
    /// <param name="orderedMatchdayIds">A permutation of current matchday identities.</param>
    public void ArrangeMatchdays(IReadOnlyList<MatchdayId> orderedMatchdayIds)
    {
        ArgumentNullException.ThrowIfNull(orderedMatchdayIds);
        EnsureStructureMutable();
        EnsurePermutation(orderedMatchdayIds, _matchdays.ConvertAll(m => m.Id));

        if (_matchdays.Select(m => m.Id).SequenceEqual(orderedMatchdayIds))
        {
            return;
        }

        var map = _matchdays.ToDictionary(m => m.Id);
        _matchdays.Clear();
        foreach (var id in orderedMatchdayIds)
        {
            _matchdays.Add(map[id]);
        }
    }
}
