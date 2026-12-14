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
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissReadyNMinusOneTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Non_root_swiss_ready_generates_round1_at_N_minus_one_after_withdraw_then_starts()
    {
        var (competition, league, swiss, stages, leagueMatches, entries) = CreateNonRootSwissReady();
        competition.Prepare(_clock);
        competition.Start(_clock);

        var withdrawn = entries[0];
        WithdrawEntry.Execute(competition, withdrawn, stages, leagueMatches, _clock);

        ChampionshipSwissPhasePlaces.IsRosterComplete(competition, swiss, stages).Should().BeTrue();
        ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, swiss).Should().HaveCount(3);

        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, swiss, stages, _clock);
        var preview = SwissNextRoundPreviewAssembler.AssemblePreview(competition, swiss, [], stages);
        preview.Ready.Should().BeTrue();
        preview.PreviewFingerprint.Should().NotBeNullOrEmpty();

        var generated = GenerateNextRound.Execute(
            competition,
            swiss,
            [],
            _clock,
            stages,
            preview.PreviewFingerprint);
        generated.AlreadyComplete.Should().BeFalse();
        generated.RoundIndex.Should().Be(1);
        generated.CreatedMatches.Should().HaveCount(1);
        generated.ByeEntryId.Should().NotBeNull();

        var summaries = StageStartReadinessGuard.ToSummaryRows(generated.CreatedMatches);
        StageStartReadinessGuard.EnsureReadyToStart(swiss, competition, summaries, stages);
        StartStage.ExecuteForLoadedMatches(swiss, _clock, generated.CreatedMatches);
        swiss.Status.Should().Be(StageStatus.Running);
    }

    private (Competition Competition, Stage League, Stage Swiss, Stage[] Stages, List<Match> LeagueMatches, EntryId[] Entries)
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
        swiss.SetSwissSettings(new SwissSettings(roundCount: 3));
        competition.AddStage(swiss.Id, _clock);

        var paths = Enumerable.Range(1, 4)
            .Select(position => new QualificationPath(
                position,
                QualificationSource.Overall(),
                new QualificationSelection(SelectionMode.Position, position),
                QualificationDestination.ForPopulation(swiss.Id)))
            .ToArray();
        league.ReplaceQualificationRules(new QualificationRules(paths), _clock);

        var leagueMatches = MaterializeAllPairings(league, competition, entries);
        foreach (var match in leagueMatches)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }

        var standing = CalculateStanding.Execute(entries, leagueMatches, league.Regulation.StandingRules!);
        var stages = new[] { league, swiss };
        ApplyQualification.Execute(league, standing, stages, _clock);
        swiss.CompositionEntries.Should().HaveCount(4);

        PrepareStage.Execute(swiss, stages, _clock);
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
