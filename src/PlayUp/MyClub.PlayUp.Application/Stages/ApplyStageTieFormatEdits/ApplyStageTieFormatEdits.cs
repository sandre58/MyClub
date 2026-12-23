// -----------------------------------------------------------------------
// <copyright file="ApplyStageTieFormatEdits.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages.ApplyStageTieFormatEdits;

/// <summary>
/// Application use case: atomically apply default and per-round TieFormat edits.
/// </summary>
public static class ApplyStageTieFormatEdits
{
    /// <summary>
    /// Applies default and round tie-format changes in one transaction.
    /// </summary>
    public static void Execute(
        Stage stage,
        Competition competition,
        TieFormat? defaultTieFormat,
        bool replaceDefault,
        IReadOnlyList<StageTieFormatRoundEdit> roundEdits,
        IReadOnlyList<Match> stageMatches,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(roundEdits);
        ArgumentNullException.ThrowIfNull(stageMatches);
        ArgumentNullException.ThrowIfNull(clock);

        StageTieFormatMatchGuard.EnsureReadyWithoutAttachedMatches(stage, stageMatches);

        var roundEditMap = new Dictionary<RoundId, TieFormat?>(roundEdits.Count);
        foreach (var edit in roundEdits)
        {
            roundEditMap[edit.RoundId] = edit.TieFormat;
        }

        // An unknown round is reported after the competition guard.
        if (roundEdits.All(edit => stage.HasRound(edit.RoundId)))
        {
            stage.EnsureTieFormatMutationAllowed(replaceDefault, defaultTieFormat, roundEditMap);
        }

        StageStructureEditGuard.EnsureDraftHeavyStructureAllowed(stage, competition, stageAccepts: true);

        foreach (var edit in roundEdits)
        {
            if (stage.Rounds.All(round => !round.Id.Equals(edit.RoundId)))
            {
                throw new DomainException(
                    $"Round '{edit.RoundId}' was not found.",
                    StageErrorCodes.RoundNotFound);
            }
        }

        if (replaceDefault)
        {
            stage.ReplaceDefaultTieFormat(defaultTieFormat, clock);
        }

        foreach (var edit in roundEdits)
        {
            stage.ReplaceRoundTieFormat(edit.RoundId, edit.TieFormat, clock);
        }
    }
}
