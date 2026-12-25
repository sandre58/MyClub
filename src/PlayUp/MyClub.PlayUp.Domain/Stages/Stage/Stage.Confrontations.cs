// -----------------------------------------------------------------------
// <copyright file="Stage.Confrontations.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    private void EnsureStructuralConfrontationSource(
        PairKey sourcePairKey,
        string errorCode = RulesErrorCodes.ProgressionRulesInvalid)
    {
        // Cup: structural identity is BracketPair.PairKey only (not FixtureId).
        if (FindBracketPair(sourcePairKey) is not null)
        {
            return;
        }

        // After materialize, a fixture may still expose the same PairKey.
        if (FindFixtureByBracketPairKey(sourcePairKey) is not null)
        {
            return;
        }

        throw new DomainException(
            $"Confrontation source '{sourcePairKey}' was not found on the stage form.",
            errorCode);
    }

    /// <summary>
    /// Winner Sorties must exit the championship-path terminal round (not an intermediate KO round).
    /// </summary>
    private void EnsureWinnerPathOnChampionshipTerminal(ProgressionPath path)
    {
        if (path.Outcome != ProgressionOutcome.Winner)
        {
            return;
        }

        if (CupShape is not null)
        {
            var pair = FindBracketPair(path.SourcePairKey);
            if (pair?.IsThirdPlace == false && pair.RoundNumber != CupShape.RoundCount)
            {
                throw new DomainException(
                    "Progression Winner path must use a source on the championship-path terminal round.",
                    RulesErrorCodes.ProgressionRulesInvalid);
            }

            return;
        }

        if (ProgressionChampionshipPath.TerminalRound(Rounds, CupShape, _bracketPairs) is null)
        {
            throw new DomainException(
                "Progression Winner path requires a championship-path terminal round.",
                RulesErrorCodes.ProgressionRulesInvalid);
        }

        var owningRound = FindRoundForProgressionSource(path.SourcePairKey);
        if (owningRound is not null
            && !ProgressionChampionshipPath.IsChampionshipTerminal(
                Rounds,
                owningRound.Id,
                CupShape,
                _bracketPairs))
        {
            throw new DomainException(
                "Progression Winner path must use a source on the championship-path terminal round.",
                RulesErrorCodes.ProgressionRulesInvalid);
        }
    }

    /// <summary>
    /// Resolves the round that owns a confrontation source PairKey (fixture bound to BracketPairKey,
    /// or entry-round when a structural BracketPair exists on a multi-round Cup).
    /// </summary>
    public Round? FindRoundForConfrontationKey(PairKey sourcePairKey)
    {
        var byPairKey = _rounds.FirstOrDefault(r =>
            r.Fixtures.Any(f =>
                string.Equals(f.BracketPairKey, sourcePairKey.Value, StringComparison.Ordinal)));
        if (byPairKey is not null)
        {
            return byPairKey;
        }

        var structural = FindBracketPair(sourcePairKey);
        return structural is null || _rounds.Count == 0
            ? null
            : CupShape is not null
                ? ResolveRoundForCupConfrontation(structural)
                : _rounds[0];
    }

    /// <summary>
    /// Resolves the effective TieFormat for a confrontation key on this stage.
    /// </summary>
    public TieFormat ResolveEffectiveTieFormatForKey(PairKey sourcePairKey)
    {
        var round = FindRoundForConfrontationKey(sourcePairKey);

        // Non-addressable confrontation keys fall back to living stage default (not round inheritance).
        return round is not null
            ? ResolveEffectiveTieFormat(round, Regulation)
            : TieFormat.ResolveEffective(null, Regulation.TieFormat);
    }

    /// <summary>
    /// Resolves the round that owns a path source PairKey (fixture bound to BracketPairKey,
    /// or entry round when a structural BracketPair exists).
    /// </summary>
    private Round? FindRoundForProgressionSource(PairKey sourcePairKey) =>
        FindRoundForConfrontationKey(sourcePairKey);

    private void EnsureProgressionThirdPlaceExitForbidden(PairKey sourcePairKey)
    {
        var pair = FindBracketPair(sourcePairKey);
        if (pair?.IsThirdPlace == true)
        {
            throw new DomainException(
                "Progression cannot exit from the third-place confrontation.",
                RulesErrorCodes.ProgressionThirdPlaceExitForbidden);
        }
    }
}
