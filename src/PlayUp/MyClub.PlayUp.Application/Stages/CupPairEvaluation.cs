// -----------------------------------------------------------------------
// <copyright file="CupPairEvaluation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

internal enum CupOccupationChannel
{
    Missing,
    Direct,
    Draw,
    Progression,
    Qualification,
    MultipleFeeds,
    InvalidFeed
}

internal enum CupPairBlockReason
{
    SlotEmpty,
    OccupantsNotDistinct,
    FeedInvalid,
    ProjectionOnly,
    DestinationNotSatisfied,
    ResolutionAmbiguous,
    OccupantConflict,
    AlreadyMaterialized
}

internal static class CupPairEvaluation
{
    internal static CupPairEvaluationResult Evaluate(CupPairEvaluationInput input)
    {
        ArgumentNullException.ThrowIfNull(input.Competition);
        ArgumentNullException.ThrowIfNull(input.Stage);
        ArgumentNullException.ThrowIfNull(input.CompetitionStages);

        var pair = input.Pair;
        var context = new CupBracketPairMaterialization.ResolutionContext(
            input.CompetitionStages,
            input.MatchSummariesByStage,
            input.PenaltiesByStage);

        var determinedForDisplay = CupBracketPairMaterialization.IsPairDetermined(
            input.Stage,
            pair,
            context);

        var slotA = input.Stage.FindSlot(pair.SlotAKey);
        var slotB = input.Stage.FindSlot(pair.SlotBKey);
        var persistedA = slotA?.EntryId;
        var persistedB = slotB?.EntryId;
        var determinedForMaterialize = persistedA is not { } home
                                       || persistedB is not { } away
                                       || !home.Equals(away);

        var materialized = CupBracketPairMaterialization.IsConfrontationMaterialized(
            input.Stage,
            pair,
            context);

        var snapshot = input.SlotFeedSnapshot
                           ?? SlotFeedSnapshotAssembler.Assemble(input.Stage, input.Draws, input.CompetitionStages);
        var sideA = EvaluateSlotSide(input, snapshot, pair.SlotAKey);
        var sideB = EvaluateSlotSide(input, snapshot, pair.SlotBKey);

        var blockers = new List<CupPairBlockReason>();
        string? errorCode = null;

        if (materialized)
        {
            blockers.Add(CupPairBlockReason.AlreadyMaterialized);
        }

        if (!determinedForMaterialize)
        {
            if ((persistedA is null && !IsSlotFedByCupForm(input.Stage, pair.SlotAKey))
                || (persistedB is null && !IsSlotFedByCupForm(input.Stage, pair.SlotBKey)))
            {
                blockers.Add(CupPairBlockReason.SlotEmpty);
                errorCode = PreferError(errorCode, ApplicationErrorCodes.MaterializationFailure);
            }
            else if (persistedA is { } homeBlocked
                     && persistedB is { } awayBlocked
                     && homeBlocked.Equals(awayBlocked))
            {
                blockers.Add(CupPairBlockReason.OccupantsNotDistinct);
                errorCode = PreferError(errorCode, ApplicationErrorCodes.MaterializationFailure);
            }
        }

        MergeSideBlockers(sideA, blockers, ref errorCode);
        MergeSideBlockers(sideB, blockers, ref errorCode);

        var channelEligible = sideA.Eligible && sideB.Eligible;
        var eligible = input.PhaseMutable
                       && !materialized
                       && determinedForMaterialize
                       && channelEligible;

        return new CupPairEvaluationResult(
            determinedForDisplay,
            determinedForMaterialize,
            materialized,
            eligible,
            blockers,
            sideA.Channel,
            sideB.Channel,
            errorCode);
    }

    internal static string ResolveMaterializeErrorCode(CupPairEvaluationResult result) =>
        result.MaterializeErrorCode ?? ApplicationErrorCodes.MaterializationFailure;

    private static void MergeSideBlockers(
        SlotSideEvaluation side,
        List<CupPairBlockReason> blockers,
        ref string? errorCode)
    {
        if (side.BlockReason is { } reason)
        {
            blockers.Add(reason);
        }

        if (side.ErrorCode is not null)
        {
            errorCode = PreferError(errorCode, side.ErrorCode);
        }
    }

    private static string PreferError(string? current, string candidate) =>
        current is null ? candidate : candidate == ApplicationErrorCodes.MaterializationOccupantConflict || current == ApplicationErrorCodes.MaterializationOccupantConflict ? ApplicationErrorCodes.MaterializationOccupantConflict : candidate == ApplicationErrorCodes.ProgressionNotAppliedForMaterialization && current == ApplicationErrorCodes.MaterializationFailure ? ApplicationErrorCodes.ProgressionNotAppliedForMaterialization : current;

    private static SlotSideEvaluation EvaluateSlotSide(
        CupPairEvaluationInput input,
        SlotFeedSnapshot snapshot,
        SlotKey slotKey)
    {
        if (input.Stage.FindSlot(slotKey.Value) is null
            || !snapshot.SlotKeys.Contains(slotKey.Value, StringComparer.Ordinal))
        {
            return new SlotSideEvaluation(
                CupOccupationChannel.Missing,
                false,
                CupPairBlockReason.FeedInvalid,
                ApplicationErrorCodes.MaterializationFailure);
        }

        var resolution = SlotFeedResolver.Resolve(snapshot, slotKey);
        var channel = MapChannel(resolution);

        if (channel is CupOccupationChannel.MultipleFeeds or CupOccupationChannel.InvalidFeed)
        {
            return new SlotSideEvaluation(
                channel,
                false,
                CupPairBlockReason.FeedInvalid,
                ApplicationErrorCodes.SlotFeedsInvalid);
        }

        var occupant = input.Stage.FindSlot(slotKey.Value)?.EntryId;
        return occupant is null && IsSlotFedByCupForm(input.Stage, slotKey)
            ? new SlotSideEvaluation(CupOccupationChannel.Missing, true, null, null)
            : channel switch
            {
                CupOccupationChannel.Missing => EvaluateMissingChannel(occupant),
                CupOccupationChannel.Direct => EvaluateDirectChannel(resolution, occupant),
                CupOccupationChannel.Draw => EvaluateDrawChannel(input.Draws, resolution, slotKey, occupant),
                CupOccupationChannel.Progression => EvaluateProgressionChannel(input, resolution, occupant),
                CupOccupationChannel.Qualification => EvaluateQualificationChannel(input, resolution, occupant),
                _ => new SlotSideEvaluation(
                    channel,
                    false,
                    CupPairBlockReason.FeedInvalid,
                    ApplicationErrorCodes.SlotFeedsInvalid)
            };
    }

    private static SlotSideEvaluation EvaluateMissingChannel(EntryId? occupant)
    {
        _ = occupant;
        return new SlotSideEvaluation(CupOccupationChannel.Missing, true, null, null);
    }

    private static SlotSideEvaluation EvaluateDirectChannel(SlotFeedResolution resolution, EntryId? occupant)
    {
        if (occupant is null)
        {
            return new SlotSideEvaluation(CupOccupationChannel.Direct, true, null, null);
        }

        if (resolution.Source is not DirectFeedSource direct)
        {
            return new SlotSideEvaluation(
                CupOccupationChannel.Direct,
                false,
                CupPairBlockReason.ResolutionAmbiguous,
                ApplicationErrorCodes.InboundResolutionAmbiguous);
        }

        var expected = direct.ConfiguredEntryId;
        return !occupant.Value.Equals(expected)
            ? new SlotSideEvaluation(
                CupOccupationChannel.Direct,
                false,
                CupPairBlockReason.OccupantConflict,
                ApplicationErrorCodes.MaterializationOccupantConflict)
            : new SlotSideEvaluation(CupOccupationChannel.Direct, true, null, null);
    }

    private static SlotSideEvaluation EvaluateDrawChannel(
        StageDraws draws,
        SlotFeedResolution resolution,
        SlotKey slotKey,
        EntryId? occupant)
    {
        if (occupant is null)
        {
            return new SlotSideEvaluation(CupOccupationChannel.Draw, true, null, null);
        }

        if (resolution.Source is not DrawFeedSource drawSource)
        {
            return new SlotSideEvaluation(
                CupOccupationChannel.Draw,
                false,
                CupPairBlockReason.ResolutionAmbiguous,
                ApplicationErrorCodes.InboundResolutionAmbiguous);
        }

        var drawId = drawSource.DrawId;
        var placement = TryGetDrawPlacementEntry(draws, drawId, slotKey);
        return placement is null
            ? new SlotSideEvaluation(
                CupOccupationChannel.Draw,
                false,
                CupPairBlockReason.ResolutionAmbiguous,
                ApplicationErrorCodes.InboundResolutionAmbiguous)
            : !occupant.Value.Equals(placement.Value)
                ? new SlotSideEvaluation(
                    CupOccupationChannel.Draw,
                    false,
                    CupPairBlockReason.OccupantConflict,
                    ApplicationErrorCodes.MaterializationOccupantConflict)
                : new SlotSideEvaluation(CupOccupationChannel.Draw, true, null, null);
    }

    private static SlotSideEvaluation EvaluateProgressionChannel(
        CupPairEvaluationInput input,
        SlotFeedResolution resolution,
        EntryId? occupant)
    {
        if (!TryResolveProgressionPath(input, resolution, out var sourceStage, out var path))
        {
            return new SlotSideEvaluation(
                CupOccupationChannel.Progression,
                false,
                CupPairBlockReason.ResolutionAmbiguous,
                ApplicationErrorCodes.InboundResolutionAmbiguous);
        }

        var replay = InboundFeedSeatResolver.ProjectProgressionEntryFromSourceFixture(
            path!,
            sourceStage!,
            input.MatchSummariesByStage);
        if (occupant is null)
        {
            return new SlotSideEvaluation(CupOccupationChannel.Progression, true, null, null);
        }

        if (replay is null)
        {
            return new SlotSideEvaluation(
                CupOccupationChannel.Progression,
                false,
                CupPairBlockReason.ResolutionAmbiguous,
                ApplicationErrorCodes.InboundResolutionAmbiguous);
        }

        var satisfaction = DestinationSatisfaction.EvaluateProgression(
            input.Stage,
            sourceStage!.Id,
            path!,
            replay.Value);
        return satisfaction != DestinationSatisfaction.Kind.Satisfied ? new SlotSideEvaluation(CupOccupationChannel.Progression, false, CupPairBlockReason.DestinationNotSatisfied, ApplicationErrorCodes.InboundDestinationNotSatisfied) : !occupant.Value.Equals(replay.Value) ? new SlotSideEvaluation(CupOccupationChannel.Progression, false, CupPairBlockReason.OccupantConflict, ApplicationErrorCodes.MaterializationOccupantConflict) : new SlotSideEvaluation(CupOccupationChannel.Progression, true, null, null);
    }

    private static SlotSideEvaluation EvaluateQualificationChannel(
        CupPairEvaluationInput input,
        SlotFeedResolution resolution,
        EntryId? occupant)
    {
        if (!TryResolveQualificationPath(input, resolution, out var sourceStage, out var path))
        {
            return new SlotSideEvaluation(
                CupOccupationChannel.Qualification,
                false,
                CupPairBlockReason.ResolutionAmbiguous,
                ApplicationErrorCodes.InboundResolutionAmbiguous);
        }

        var replay = InboundFeedSeatResolver.ResolveQualificationEntry(
            path!,
            input.Stage,
            sourceStage!,
            input.MatchSummariesByStage,
            input.PenaltiesByStage);
        if (occupant is null)
        {
            return new SlotSideEvaluation(CupOccupationChannel.Qualification, true, null, null);
        }

        if (replay is null)
        {
            return new SlotSideEvaluation(
                CupOccupationChannel.Qualification,
                false,
                CupPairBlockReason.ResolutionAmbiguous,
                ApplicationErrorCodes.InboundResolutionAmbiguous);
        }

        var satisfaction = DestinationSatisfaction.EvaluateQualification(
            input.Stage,
            sourceStage!.Id,
            path!,
            replay.Value);
        return satisfaction != DestinationSatisfaction.Kind.Satisfied ? new SlotSideEvaluation(CupOccupationChannel.Qualification, false, CupPairBlockReason.DestinationNotSatisfied, ApplicationErrorCodes.InboundDestinationNotSatisfied) : !occupant.Value.Equals(replay.Value) ? new SlotSideEvaluation(CupOccupationChannel.Qualification, false, CupPairBlockReason.OccupantConflict, ApplicationErrorCodes.MaterializationOccupantConflict) : new SlotSideEvaluation(CupOccupationChannel.Qualification, true, null, null);
    }

    private static bool TryResolveProgressionPath(
        CupPairEvaluationInput input,
        SlotFeedResolution resolution,
        out Stage? sourceStage,
        out ProgressionPath? path)
    {
        sourceStage = null;
        path = null;
        if (resolution.Source is not ProgressionFeedSource progression)
        {
            return false;
        }

        sourceStage = input.CompetitionStages.FirstOrDefault(stage => stage.Id.Equals(progression.SourceStageId))!;

        if (sourceStage.Regulation.ProgressionRules is not { } rules)
        {
            return false;
        }

        path = rules.Paths.FirstOrDefault(candidate =>
            string.Equals(candidate.SourcePairKey, progression.SourcePairKey, StringComparison.Ordinal)
            && candidate.Outcome == progression.Outcome
            && string.Equals(candidate.Destination.SlotKey, resolution.SlotKey, StringComparison.Ordinal));
        return path is not null;
    }

    private static bool TryResolveQualificationPath(
        CupPairEvaluationInput input,
        SlotFeedResolution resolution,
        out Stage? sourceStage,
        out QualificationPath? path)
    {
        sourceStage = null;
        path = null;
        if (resolution.Source is not QualificationFeedSource qualification)
        {
            return false;
        }

        sourceStage = input.CompetitionStages.FirstOrDefault(stage => stage.Id.Equals(qualification.SourceStageId))!;

        if (sourceStage.Regulation.QualificationRules is not { } rules)
        {
            return false;
        }

        path = rules.Paths.FirstOrDefault(candidate =>
            candidate.Order == qualification.PathOrder
            && string.Equals(candidate.Destination.SlotKey, resolution.SlotKey, StringComparison.Ordinal));
        return path is not null;
    }

    private static EntryId? TryGetDrawPlacementEntry(StageDraws draws, DrawId drawId, SlotKey slotKey)
    {
        var draw = draws.Draws.FirstOrDefault(candidate => candidate.Id.Equals(drawId));
        if (draw is null
            || draw.Status != DrawStatus.Published
            || draw.Resolution.State != DrawResolutionState.Resolved)
        {
            return null;
        }

        var placement = draw.Resolution.SlotResults
            .FirstOrDefault(result => string.Equals(result.SlotKey, slotKey.Value, StringComparison.Ordinal));
        return placement?.EntryId;
    }

    private static bool IsSlotFedByCupForm(Stage stage, SlotKey slotKey)
    {
        if (stage.CupShape is null)
        {
            return false;
        }

        var normalized = SlotKey.Create(slotKey).Value;
        return stage.BracketPairs.Any(pair =>
            (pair.SlotAFeed is not null
             && string.Equals(SlotKey.Create(pair.SlotAKey).Value, normalized, StringComparison.Ordinal))
            || (pair.SlotBFeed is not null
                && string.Equals(SlotKey.Create(pair.SlotBKey).Value, normalized, StringComparison.Ordinal)));
    }

    private static CupOccupationChannel MapChannel(SlotFeedResolution resolution) =>
        resolution.Status switch
        {
            FeedResolutionStatus.Missing => CupOccupationChannel.Missing,
            FeedResolutionStatus.MultipleFeeds => CupOccupationChannel.MultipleFeeds,
            FeedResolutionStatus.InvalidFeed => CupOccupationChannel.InvalidFeed,
            FeedResolutionStatus.Unique => resolution.Source!.Kind switch
            {
                FeedKind.Direct => CupOccupationChannel.Direct,
                FeedKind.Draw => CupOccupationChannel.Draw,
                FeedKind.Progression => CupOccupationChannel.Progression,
                FeedKind.Qualification => CupOccupationChannel.Qualification,
                _ => CupOccupationChannel.InvalidFeed
            },
            _ => CupOccupationChannel.InvalidFeed
        };

    private readonly record struct SlotSideEvaluation(
        CupOccupationChannel Channel,
        bool Eligible,
        CupPairBlockReason? BlockReason,
        string? ErrorCode);
}

internal readonly record struct CupPairEvaluationInput(
    Competition Competition,
    Stage Stage,
    StageDraws Draws,
    BracketPair Pair,
    IReadOnlyList<Stage> CompetitionStages,
    IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? MatchSummariesByStage,
    bool PhaseMutable,
    IReadOnlyDictionary<StageId, StageStandingPenalties> PenaltiesByStage,
    SlotFeedSnapshot? SlotFeedSnapshot = null);

internal readonly record struct CupPairEvaluationResult(
    bool DeterminedForDisplay,
    bool DeterminedForMaterialize,
    bool Materialized,
    bool EligibleForMaterialize,
    IReadOnlyList<CupPairBlockReason> MaterializeBlockReasons,
    CupOccupationChannel? SideAChannel,
    CupOccupationChannel? SideBChannel,
    string? MaterializeErrorCode);
