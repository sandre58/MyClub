// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneDrawSupport.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Shared Swiss round 1 draw discovery and roster conformance.
/// </summary>
internal static class SwissRoundOneDrawSupport
{
    internal static Draw? TryGetActiveSwissDraw(Stage stage)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return stage.Draws.FirstOrDefault(draw =>
            draw.Kind == DrawResolutionKind.Swiss && draw.Status != DrawStatus.Cancelled);
    }

    internal static Draw? TryGetPublishedSwissDraw(Stage stage) =>
        TryGetActiveSwissDraw(stage) is { Status: DrawStatus.Published } draw ? draw : null;

    internal static bool RequiresPublishedDrawForNewRoundOne(Stage stage) =>
        !SwissRoundOneDrawConsumption.HasRoundOneMaterialization(stage);

    internal static bool DrawEntrySetMatchesActiveRoster(
        Draw draw,
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(draw);
        if (draw.Inputs is null)
        {
            return false;
        }

        var roster = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);
        var drawEntries = draw.Inputs.Entries.OrderBy(id => id.Value).ToList();
        var rosterOrdered = roster.OrderBy(id => id.Value).ToList();
        return drawEntries.Count == rosterOrdered.Count
               && drawEntries.Zip(rosterOrdered).All(pair => pair.First.Equals(pair.Second));
    }

    internal static void CancelPublishedSwissDrawWhenRoundOneRemovedInReady(
        Stage stage,
        int removedRoundNumber,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        if (removedRoundNumber != 1 || stage.Status is not StageStatus.Ready)
        {
            return;
        }

        var published = TryGetPublishedSwissDraw(stage);
        if (published is null)
        {
            return;
        }

        CancelDraw.Execute(stage, published.Id, clock);
    }

    internal static SwissPairingResult BuildRoundOnePairingFromDraw(Draw draw)
    {
        ArgumentNullException.ThrowIfNull(draw);
        if (draw is not { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Published })
        {
            throw new ApplicationFailureException(
                "Published Swiss round 1 draw is required.",
                ApplicationErrorCodes.SwissRoundOneDrawRequired);
        }

        return SwissDrawGenerator.ToPairingResult(draw.Resolution.SwissCases);
    }
}
