// -----------------------------------------------------------------------
// <copyright file="StructureOperationalExitEditGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Allows qualification and progression exit edits on Draft or Ready upstream when no production is attached.
/// </summary>
internal static class StructureOperationalExitEditGuard
{
    /// <summary>
    /// Rejects exit-rule edits when stage status alone forbids them, without loading matches.
    /// </summary>
    internal static void EnsureStatusAllowsExitEditWithoutMatches(Stage upstream, string ruleKind)
    {
        ArgumentNullException.ThrowIfNull(upstream);

        if (upstream.Capabilities.CanEditOperationalAuthoring)
        {
            return;
        }

        throw new ApplicationFailureException(
            $"{ruleKind} cannot be replaced while stage status is '{upstream.Status}'.",
            ApplicationErrorCodes.StructureNotMutable);
    }

    internal static void Ensure(Stage upstream, IReadOnlyList<Match>? upstreamMatches, string ruleKind)
    {
        ArgumentNullException.ThrowIfNull(upstream);

        var attached = upstreamMatches is not null
                       && StageAttachedProduction.HasAttachedMatches(upstream, upstreamMatches);
        if (DenialCode(upstream, attached) is not { } code)
        {
            return;
        }

        var message = !upstream.Capabilities.CanEditOperationalAuthoring
            ? $"{ruleKind} cannot be replaced while stage status is '{upstream.Status}'."
            : $"{ruleKind} cannot be replaced while matches are attached to stage '{upstream.Id}'.";
        throw new ApplicationFailureException(message, code);
    }

    /// <summary>
    /// Same predicate as <see cref="Ensure"/>, as a block code for draw-action projection.
    /// </summary>
    /// <returns><see cref="ApplicationErrorCodes.StructureNotMutable"/> or <see langword="null" />.</returns>
    internal static string? DenialCode(Stage stage, bool hasAttachedMatches)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return stage.Capabilities.CanEditStructure
            ? null
            : !stage.Capabilities.CanEditOperationalAuthoring
                ? ApplicationErrorCodes.StructureNotMutable
                : hasAttachedMatches && !AllowsOperationalEditsDespiteAttachedProduction(stage)
                    ? ApplicationErrorCodes.StructureNotMutable
                    : null;
    }

    /// <summary>
    /// Cup and Swiss: an incomplete entry round may still be completed while partial production exists.
    /// </summary>
    private static bool AllowsOperationalEditsDespiteAttachedProduction(Stage stage)
    {
        var format = StructureSkeleton.InferFormat(stage);
        return format == StructureFormatKind.Cup
            ? CupCanonicalEntryRoundStartGate.BlocksStart(stage, [stage])
            : format == StructureFormatKind.Swiss && SwissEntryRoundStillEditable(stage);
    }

    /// <summary>
    /// A Swiss entry round stays editable while a case is empty or a pair has no match.
    /// </summary>
    private static bool SwissEntryRoundStillEditable(Stage stage) =>
        stage.SwissSettings?.TeamCount is not null
            && (CupEntryRoundStartRules.FirstEmptySwissCase(stage) is not null || EntryRoundShape.For(stage).Pairs.Any(pair =>
                stage.FindFixtureByBracketPairKey(pair.PairKey) is not { Attachments.Count: > 0 }));
}
