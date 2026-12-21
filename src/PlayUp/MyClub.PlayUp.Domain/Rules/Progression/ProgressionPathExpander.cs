// -----------------------------------------------------------------------
// <copyright file="ProgressionPathExpander.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Expands <see cref="ProgressionIntent"/> into atomic <see cref="ProgressionPath"/>.
/// Cup: Expand on <see cref="BracketPair"/> order (PairKey) — fixtures not required at Save.
/// </summary>
public static class ProgressionPathExpander
{
    /// <summary>
    /// Materializes intents into paths using the source stage form.
    /// </summary>
    /// <param name="intents">Authoring intents.</param>
    /// <param name="rounds">Rounds of the rules-owning stage.</param>
    /// <param name="bracketPairs">Cup structural pairs (required — PairKey identity).</param>
    /// <param name="cupShape">Optional cup tree shape for championship terminal resolution.</param>
    /// <returns>Derived paths (non-empty when intents non-empty).</returns>
    public static IReadOnlyList<ProgressionPath> Materialize(
        IReadOnlyList<ProgressionIntent> intents,
        IReadOnlyList<Round> rounds,
        IReadOnlyList<BracketPair> bracketPairs,
        CupShape? cupShape = null)
    {
        ArgumentNullException.ThrowIfNull(intents);
        ArgumentNullException.ThrowIfNull(rounds);
        ArgumentNullException.ThrowIfNull(bracketPairs);

        return intents.Count == 0 ? throw new DomainException("Progression intents require at least one intent.", RulesErrorCodes.ProgressionRulesInvalid) : intents.Select(i => i.Order).Distinct().Count() != intents.Count ? throw new DomainException("Progression intent orders must be unique.", RulesErrorCodes.ProgressionRulesInvalid) : bracketPairs.Count == 0 ? throw new DomainException("Progression Expand requires BracketPairs (Cup V1 PairKey identity).", RulesErrorCodes.ProgressionRulesInvalid) : (IReadOnlyList<ProgressionPath>)MaterializeFromPairs(intents, rounds, bracketPairs, cupShape);
    }

    /// <summary>
    /// Builds a singleton intent for one path (atomic path-list authoring).
    /// </summary>
    public static ProgressionIntent ToSingletonIntent(
        ProgressionPath path,
        RoundId roundId,
        IntentId? id = null) =>
        new(
            id ?? IntentId.New(),
            1,
            roundId,
            path.Outcome,
            path.Destination.StageId,
            path.Destination.TargetsSlot ? [path.Destination.SlotKey!] : null,
            path.Destination.TargetsGroup ? [path.Destination.GroupId!.Value] : null,
            path.Destination.TargetsForm);

    private static List<ProgressionPath> MaterializeFromPairs(
        IReadOnlyList<ProgressionIntent> intents,
        IReadOnlyList<Round> rounds,
        IReadOnlyList<BracketPair> bracketPairs,
        CupShape? cupShape)
    {
        var roundById = rounds.ToDictionary(r => r.Id);
        var orderedPairs = bracketPairs
            .OrderBy(p => p.PairKey, StringComparer.Ordinal)
            .ToArray();
        var paths = new List<ProgressionPath>();

        foreach (var intent in intents.OrderBy(i => i.Order))
        {
            if (!roundById.TryGetValue(intent.RoundId, out _))
            {
                throw new DomainException(
                    $"Progression intent round '{intent.RoundId}' was not found on the source stage.",
                    RulesErrorCodes.ProgressionRulesInvalid);
            }

            if (intent.Outcome == ProgressionOutcome.Winner
                && !ProgressionChampionshipPath.IsChampionshipTerminal(
                    rounds,
                    intent.RoundId,
                    cupShape,
                    bracketPairs))
            {
                throw new DomainException(
                    "Progression Winner intent must use the championship-path terminal round.",
                    RulesErrorCodes.ProgressionRulesInvalid);
            }

            var sourceKeys = SourcePairKeysForIntent(
                intent,
                rounds,
                orderedPairs,
                cupShape,
                bracketPairs);
            paths.AddRange(ExpandZip(intent, sourceKeys));
        }

        return paths;
    }

    private static string[] SourcePairKeysForIntent(
        ProgressionIntent intent,
        IReadOnlyList<Round> rounds,
        BracketPair[] orderedPairs,
        CupShape? cupShape,
        IReadOnlyList<BracketPair> bracketPairs)
    {
        if (cupShape is null)
        {
            return [.. orderedPairs.Select(p => p.PairKey)];
        }

        var pairKeys = orderedPairs
            .Where(p =>
            {
                var owning = CupBracketRoundMapping.ResolveRoundOwningPair(
                    rounds,
                    cupShape,
                    bracketPairs,
                    p);
                return owning?.Id.Equals(intent.RoundId) == true;
            })
            .Select(p => p.PairKey)
            .ToArray();
        return pairKeys;
    }

    private static IEnumerable<ProgressionPath> ExpandZip(
        ProgressionIntent intent,
        string[] sourceKeys)
    {
        if (intent.TargetsPopulation)
        {
            var destination = PathDestination.ForPopulation(intent.DestinationStageId, RuleKind.Progression);
            return sourceKeys.Select(key =>
                new ProgressionPath(key, intent.Outcome, destination));
        }

        if (!intent.TargetsForm)
        {
            return intent.TargetsGroup
                ? intent.DestinationGroupIds.Count != sourceKeys.Length
                    ? throw new DomainException(
                        "Progression place destination group ids count must equal expand source count.",
                        RulesErrorCodes.ProgressionRulesInvalid)
                    : sourceKeys.Select((key, i) => new ProgressionPath(
                        key,
                        intent.Outcome,
                        PathDestination.ForGroup(
                            intent.DestinationStageId,
                            intent.DestinationGroupIds[i],
                            RuleKind.Progression)))
                : intent.DestinationSlotKeys.Count != sourceKeys.Length
                    ? throw new DomainException(
                        "Progression place destination slot keys count must equal expand source count.",
                        RulesErrorCodes.ProgressionRulesInvalid)
                    : sourceKeys.Select((key, i) => new ProgressionPath(
                        key,
                        intent.Outcome,
                        PathDestination.ForSlot(intent.DestinationStageId, intent.DestinationSlotKeys[i], RuleKind.Progression)));
        }

        {
            var destination = PathDestination.ForForm(intent.DestinationStageId, RuleKind.Progression);
            return sourceKeys.Select(key =>
                new ProgressionPath(key, intent.Outcome, destination));
        }
    }
}
