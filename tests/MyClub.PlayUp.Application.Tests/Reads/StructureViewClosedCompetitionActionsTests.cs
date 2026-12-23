// -----------------------------------------------------------------------
// <copyright file="StructureViewClosedCompetitionActionsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructureViewClosedCompetitionActionsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(CompetitionStatus.Completed, new[] { StructureViewAssembler.ActionRenameStage })]
    [InlineData(CompetitionStatus.Archived, new string[0])]
    public void Closed_competition_only_offers_the_stage_actions_it_accepts(
        CompetitionStatus status,
        string[] expected)
    {
        var competition = CreateCompetition.Execute("Closed", _clock);
        var stage = ConfigureStructure
            .Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty)
            .Stage;
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        competition.Prepare(_clock);
        StartCompetition.Execute(competition, _clock);
        competition.Complete(CompletionMode.Administrative, _clock);
        if (status == CompetitionStatus.Archived)
        {
            competition.Archive(_clock);
        }

        var view = StructureViewAssembler.Assemble(
            competition,
            [stage],
            new[] { stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>());

        view.Stages.Single().Actions.Should().Equal(expected);
    }
}
