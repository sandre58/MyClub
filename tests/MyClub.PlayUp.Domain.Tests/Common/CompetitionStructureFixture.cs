// -----------------------------------------------------------------------
// <copyright file="CompetitionStructureFixture.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.Tests.Common;

internal static class CompetitionStructureFixture
{
    private static readonly FakeClock Clock = new(new DateTimeOffset(2026, 8, 16, 12, 0, 0, TimeSpan.Zero));

    public static InboundFeeds For(Stage target, params Stage[] competitionStages) =>
        For(target, (IReadOnlyList<Stage>)competitionStages);

    public static InboundFeeds For(Stage target, IReadOnlyList<Stage> competitionStages)
    {
        var stages = competitionStages.Any(stage => stage.Id.Equals(target.Id))
            ? competitionStages
            : [target, .. competitionStages];
        var competition = Competition.Create(
            new CompetitionName("Test"),
            SampleRegulations.Standard(),
            target.CompetitionId,
            Clock);
        foreach (var stage in stages)
        {
            if (!competition.StageIds.Contains(stage.Id))
            {
                competition.AddStage(stage.Id, Clock);
            }
        }

        return CompetitionStructure.Create(competition, stages).GetInboundFeedsFor(target.Id);
    }

    public static Competition CompetitionOwning(params Stage[] stages)
    {
        var competition = Competition.Create(
            new CompetitionName("Test"),
            SampleRegulations.Standard(),
            stages[0].CompetitionId,
            Clock);
        foreach (var stage in stages)
        {
            if (!competition.StageIds.Contains(stage.Id))
            {
                competition.AddStage(stage.Id, Clock);
            }
        }

        return competition;
    }
}
