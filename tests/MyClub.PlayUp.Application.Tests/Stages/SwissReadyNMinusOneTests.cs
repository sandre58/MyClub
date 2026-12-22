// -----------------------------------------------------------------------
// <copyright file="SwissReadyNMinusOneTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissReadyNMinusOneTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Non_root_swiss_ready_generates_round1_at_N_minus_one_after_withdraw_then_starts()
    {
        var (competition, _, swiss, stages, leagueMatches, entries) = CreateNonRootSwissReady();
        competition.Prepare(_clock);
        competition.Start(_clock);

        var withdrawn = entries[0];
        WithdrawEntry.Execute(competition, withdrawn, stages, leagueMatches, _clock);

        swiss.SwissSettings!.TeamCount.Should().Be(4);
        swiss.Slots.Should().HaveCount(4);
        ChampionshipSwissPhasePlaces.IsRosterComplete(competition, swiss, stages).Should().BeTrue();
        ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, swiss).Should().HaveCount(3);

        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, swiss, [], stages, new Dictionary<StageId, StageStandingPenalties>());
        preview.Ready.Should().BeFalse();
        preview.Pairs.Should().BeEmpty();
        preview.PreviewFingerprint.Should().BeNull();
        preview.BlockerCodes.Should().Contain(SwissGenerateNextRoundBlockers.RoundOneRequiresCaseMaterialization);

        var act = () => GenerateNextRound.Execute(competition, swiss, [], _clock, stages, new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        swiss.Matchdays.Should().BeEmpty();
    }

    private (Competition Competition, Stage League, Stage Swiss, Stage[] Stages, List<Match> LeagueMatches, EntryId[]
        Entries)
        CreateNonRootSwissReady()
    {
        var competition = CreateCompetition.Execute($"Swiss non-root {Guid.NewGuid():N}", _clock);
        var entries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();

        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        league.ReplaceAffectationAuthoring(entries, _clock);

        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(swiss.Id, _clock);

        var paths = Enumerable.Range(1, 4)
            .Select(position => new QualificationPath(
                position,
                QualificationSource.Overall(),
                new QualificationSelection(SelectionMode.Position, position),
                PathDestination.ForPopulation(swiss.Id)))
            .ToArray();
        league.ReplaceQualificationRules(new QualificationRules(paths), _clock);

        var leagueMatches = MaterializeAllPairings(league, competition, entries);
        foreach (var match in leagueMatches)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }

        var standing = CalculateStanding.Execute(entries, leagueMatches, league.Regulation.StandingRules!, []);
        var stages = new[] { league, swiss };
        ApplyQualification.Execute(league, standing, stages, new Dictionary<StageId, StageStandingPenalties>(), _clock);
        swiss.CompositionEntries.Should().HaveCount(4);

        PrepareStage.Execute(swiss, stages.DrawsByStage(), stages, _clock);
        swiss.Status.Should().Be(StageStatus.Ready);

        return (competition, league, swiss, stages, leagueMatches, entries);
    }

    private List<Match> MaterializeAllPairings(Stage league, Competition competition, EntryId[] entries)
    {
        var matches = new List<Match>();
        for (var i = 0; i < entries.Length; i++)
        {
            for (var j = i + 1; j < entries.Length; j++)
            {
                matches.Add(Match.Create(competition.Id, league.Id, entries[i], entries[j], _clock));
            }
        }

        return matches;
    }
}
