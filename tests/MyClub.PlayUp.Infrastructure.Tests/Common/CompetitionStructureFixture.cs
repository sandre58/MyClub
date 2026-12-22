// -----------------------------------------------------------------------
// <copyright file="CompetitionStructureFixture.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Infrastructure.Tests.Common;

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

    public static void ReplaceProgressionRules(
        Stage source,
        ProgressionRules? rules,
        IClock clock,
        IReadOnlyList<Stage> competitionStages) =>
        StructureFor(source, competitionStages).ReplaceProgressionRules(source, rules, clock);

    public static CompetitionStructure StructureFor(Stage anchor, IReadOnlyList<Stage> competitionStages)
    {
        var stages = competitionStages.Any(stage => stage.Id.Equals(anchor.Id))
            ? competitionStages
            : [anchor, .. competitionStages];
        var competition = Competition.Create(
            new CompetitionName("Test"),
            SampleRegulations.Standard(),
            anchor.CompetitionId,
            Clock);
        foreach (var stage in stages)
        {
            if (!competition.StageIds.Contains(stage.Id))
            {
                competition.AddStage(stage.Id, Clock);
            }
        }

        return CompetitionStructure.Create(competition, stages);
    }
}
