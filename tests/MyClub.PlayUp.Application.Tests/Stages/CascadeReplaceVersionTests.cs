// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceVersionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Stages.ReleaseResolution;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CascadeReplaceVersionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Compute_differs_when_shootout_inverts_with_same_play_score()
    {
        var stages = MinimalStages();
        var matchBefore = PlayedMatch(new Score(1, 1), true, new PenaltyShootoutScore(5, 4));
        var matchAfter = PlayedMatch(new Score(1, 1), true, new PenaltyShootoutScore(4, 5));

        Compute(stages, [matchBefore]).Should().NotBe(Compute(stages, [matchAfter]));
    }

    [Fact]
    public void Compute_is_stable_when_result_unchanged()
    {
        var stages = MinimalStages();
        var match = PlayedMatch(new Score(2, 2), true, new PenaltyShootoutScore(5, 4));

        Compute(stages, [match]).Should().Be(Compute(stages, [match]));
    }

    [Fact]
    public void Compute_differs_when_only_extra_time_played_changes_on_equal_score()
    {
        var stages = MinimalStages();
        var withoutEt = PlayedMatch(new Score(0, 0));
        var withEt = PlayedMatch(new Score(0, 0), true);

        Compute(stages, [withoutEt]).Should().NotBe(Compute(stages, [withEt]));
    }

    [Fact]
    public void Compute_differs_when_standing_ranking_criteria_change()
    {
        var (_, stages, matches, league) = LeagueQualificationSetup();
        var before = Compute(stages, matches);

        league.ReplaceRegulation(
            league.Regulation.WithStandingRules(
                new StandingRules(
                    league.Regulation.StandingRules!.Points,
                    [
                        RankingCriterion.GoalsFor,
                        RankingCriterion.Points,
                        RankingCriterion.GoalDifference,
                        RankingCriterion.HeadToHead
                    ],
                    league.Regulation.StandingRules.HeadToHeadMode)),
            _clock);

        Compute(stages, matches).Should().NotBe(before);
    }

    [Fact]
    public void Compute_differs_when_qualification_rules_change()
    {
        var (_, stages, matches, league) = LeagueQualificationSetup();
        var terminal = stages[1];
        var before = Compute(stages, matches);

        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForSlot(terminal.Id, "Champ"))
            ]),
            _clock);

        Compute(stages, matches).Should().NotBe(before);
    }

    [Fact]
    public void Compute_differs_when_standing_penalty_is_added()
    {
        var (_, stages, matches, league) = LeagueQualificationSetup();
        var entry = matches[0].HomeEntryId
                    ?? throw new InvalidOperationException("Expected a home entry on the league match.");
        var penalties = new Dictionary<StageId, StageStandingPenalties> { [league.Id] = new StageStandingPenalties(league.Id) };
        var before = Compute(stages, matches, penalties);

        penalties[league.Id].AddPenalty(league.Capabilities, entry, 3, _clock);

        Compute(stages, matches, penalties).Should().NotBe(before);
    }

    [Fact]
    public void Compute_differs_when_round_tie_format_changes()
    {
        var competition = CreateCompetition.Execute("Cup tie", _clock);
        var cup = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(cup.Id, _clock);
        var round = cup.AddRound("R", null, _clock);
        var stages = new List<Stage> { cup };
        var before = Compute(stages, []);

        cup.ReplaceRoundTieFormat(
            round.Id,
            new TieFormat(TieFormat.TwoLegs, true, awayGoalsRule: new AwayGoalsRule()),
            _clock);

        Compute(stages, []).Should().NotBe(before);
    }

    [Fact]
    public void Compute_differs_when_slot_resolution_provenance_changes_without_entry_change()
    {
        var (_, stages, matches, _) = LeagueQualificationSetup();
        var terminal = stages[1];
        var occupant = terminal.FindSlot("Champ")!.EntryId!;
        var before = Compute(stages, matches);

        terminal.WriteSlotResolutionProvenance(
            "Champ",
            new ResolutionProvenance(
                ResolutionProvenanceKind.Qualification,
                "Q|1|Overall",
                "fingerprint-after-change"));

        Compute(stages, matches).Should().NotBe(before);
        terminal.FindSlot("Champ")!.EntryId.Should().Be(occupant);
    }

    [Fact]
    public void Compute_differs_when_draw_resolution_changes()
    {
        var competition = CreateCompetition.Execute("Draw cup", _clock);
        var entries = Enumerable.Range(0, 4).Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id).ToArray();
        var cup = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        cup.AddSlot("S1");
        cup.AddSlot("S2");
        cup.AddSlot("S3");
        cup.AddSlot("S4");
        competition.AddStage(cup.Id, _clock);
        var stages = new List<Stage> { cup };
        var draws = stages.DrawsByStage();
        var draw = cup.CreateDraw(DrawResolutionKind.Slot, _clock);
        cup.ConfigureDrawInputs(
            draw.Id,
            DrawInputs.ForSlot(entries));
        var penalties = new Dictionary<StageId, StageStandingPenalties>();
        var before = Compute(stages, [], penalties, draws);

        cup.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(entries[0], "S1"),
                new SlotDrawPlacement(entries[1], "S2"),
                new SlotDrawPlacement(entries[2], "S3"),
                new SlotDrawPlacement(entries[3], "S4")
            ]),
            _clock);

        Compute(stages, [], penalties, draws).Should().NotBe(before);
    }

    [Fact]
    public void Stale_preview_token_is_refused_on_definitive_release_confirm()
    {
        var (competition, stages, matches, league) = LeagueQualificationSetup();
        Complete(league);
        competition.Prepare(_clock);
        competition.Start(_clock);
        var planned = ReleaseDefinitiveResolutions.Plan(
            competition,
            league.Id,
            null,
            stages,
            stages.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        matches[0].CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 3)), _clock);
        Compute(stages, matches).Should().NotBe(planned.VersionToken);

        var act = () => ReleaseDefinitiveResolutions.Execute(
            competition,
            league.Id,
            null,
            planned.VersionToken,
            Places(planned),
            stages,
            stages.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseConflict);
    }

    private static DefinitiveResolutionReleasePlace[] Places(DefinitiveResolutionReleaseResult result) =>
    [
        .. result.Releases
            .Where(row => !row.SideEffect)
            .Select(row => new DefinitiveResolutionReleasePlace(
                row.StageId, row.Target, row.EntryId, row.SlotKey, row.GroupId))
    ];

    private static string Compute(
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties>? penaltiesByStage = null,
        IReadOnlyDictionary<StageId, StageDraws>? drawsByStage = null) =>
        CascadeReplaceVersion.Compute(
            stages,
            matches,
            drawsByStage ?? new List<Stage>(stages).DrawsByStage(),
            penaltiesByStage ?? new Dictionary<StageId, StageStandingPenalties>());

    private Match PlayedMatch(
        Score score,
        bool extraTime = false,
        PenaltyShootoutScore? shootout = null)
    {
        var home = EntryId.New();
        var away = EntryId.New();
        var match = Match.Create(CompetitionId.New(), StageId.New(), home, away, _clock);
        match.Start(_clock);
        match.Finish(
            new MatchResult(ResultType.Played, score, extraTime, shootout),
            _clock);
        return match;
    }

    private IReadOnlyList<Stage> MinimalStages() =>
    [
        Stage.Create(CompetitionId.New(), new StageName("S"), SampleRegulations.Standard(), _clock)
    ];

    private (Competition Competition, List<Stage> Stages, List<Match> Matches, Stage League) LeagueQualificationSetup()
    {
        var competition = CreateCompetition.Execute($"League {Guid.NewGuid():N}", _clock);
        var first = AddEntry.Execute(competition, "A", _clock).Id;
        var second = AddEntry.Execute(competition, "B", _clock).Id;
        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var terminal = Stage.Create(competition.Id, new StageName("Final"), SampleRegulations.Standard(), _clock);
        terminal.AddSlot("Champ");
        competition.AddStage(terminal.Id, _clock);
        var match = Match.Create(competition.Id, league.Id, first, second, _clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        var matches = new List<Match> { match };
        var standing = CalculateStanding.Execute([first, second], matches, league.Regulation.StandingRules!, []);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(terminal.Id, "Champ"))
            ]),
            _clock);
        ApplyQualification.Execute(
            league,
            standing,
            [league, terminal],
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);
        return (competition, [league, terminal], matches, league);
    }

    private void Complete(Stage stage)
    {
        if (stage.Matchdays.Count == 0 && stage.Rounds.Count == 0 && stage.Groups.Count == 0)
        {
            stage.AddMatchday(1, _clock);
        }

        if (stage.Status == StageStatus.Draft)
        {
            stage.Prepare(_clock);
        }

        if (stage.Status == StageStatus.Ready)
        {
            stage.Start(_clock, []);
        }

        stage.Complete(_clock);
    }
}
