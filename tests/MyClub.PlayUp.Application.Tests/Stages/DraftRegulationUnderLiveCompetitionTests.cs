// -----------------------------------------------------------------------
// <copyright file="DraftRegulationUnderLiveCompetitionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Regulation of a Draft phase while the competition is Running or Suspended.
/// </summary>
public sealed class DraftRegulationUnderLiveCompetitionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(CompetitionStatus.Running)]
    [InlineData(CompetitionStatus.Suspended)]
    public void Extra_time_and_shootout_can_be_added_to_a_final_that_has_not_started(CompetitionStatus liveStatus)
    {
        var (competition, final) = CreateDraftFinal(liveStatus);

        ReplaceStageMatchRules.Execute(final, competition, WithExtraTimeAndShootout(final.Regulation.MatchRules), _clock);
        ApplyStageTieFormatEdits.Execute(
            final,
            competition,
            new TieFormat(
                TieFormat.SingleLeg,
                false,
                extraTimeRule: new ExtraTimeRule(),
                penaltyShootoutRule: new PenaltyShootoutRule()),
            true,
            [],
            [],
            _clock);

        final.Status.Should().Be(StageStatus.Draft);
        final.Regulation.MatchRules.ExtraTimePolicy.Should().NotBeNull();
        final.Regulation.MatchRules.PenaltyShootoutPolicy.Should().NotBeNull();
        final.Regulation.TieFormat!.ExtraTimeRule.Should().NotBeNull();
        final.Regulation.TieFormat.PenaltyShootoutRule.Should().NotBeNull();
    }

    [Theory]
    [InlineData(CompetitionStatus.Running)]
    [InlineData(CompetitionStatus.Suspended)]
    public void Standing_rules_can_be_specialised_then_bound_back_to_the_competition(CompetitionStatus liveStatus)
    {
        var (competition, league) = CreateDraftLeague(liveStatus);
        var specialised = new StandingRules(new PointsPolicy(2, 1, 0), [RankingCriterion.Points]);

        ReplaceStageStandingRules.Execute(league, competition, specialised, _clock);
        league.Regulation.StandingRules.Should().Be(specialised);

        BindStageRegulation.Execute(league, competition, BindStageRegulationScope.Standing, _clock);

        league.Regulation.StandingRules.Should().Be(competition.Regulation.StandingRules);
        league.Status.Should().Be(StageStatus.Draft);
    }

    [Theory]
    [InlineData(CompetitionStatus.Running)]
    [InlineData(CompetitionStatus.Suspended)]
    public void Match_rules_can_be_bound_back_and_draw_and_round_rules_replaced(CompetitionStatus liveStatus)
    {
        var (competition, final) = CreateDraftFinal(liveStatus);
        var roundId = final.Rounds[0].Id;
        var roundFormat = new TieFormat(TieFormat.SingleLeg, false, penaltyShootoutRule: new PenaltyShootoutRule());

        ReplaceStageMatchRules.Execute(final, competition, WithExtraTimeAndShootout(final.Regulation.MatchRules), _clock);
        BindStageRegulation.Execute(final, competition, BindStageRegulationScope.Match, _clock);
        ReplaceStageDrawRules.Execute(final, final.DrawsOf(), competition, new DrawRules(DrawMode.Random), _clock);
        ReplaceRoundTieFormat.Execute(final, competition, roundId, roundFormat, [], _clock);

        final.Regulation.MatchRules.Should().Be(competition.Regulation.MatchRules);
        final.Regulation.DrawRules!.Mode.Should().Be(DrawMode.Random);
        final.Rounds[0].TieFormat.Should().Be(roundFormat);

        ApplyStageTieFormatEdits.Execute(
            final,
            competition,
            null,
            false,
            [new StageTieFormatRoundEdit(roundId, null)],
            [],
            _clock);

        final.Rounds[0].TieFormat.Should().BeNull();
        final.Status.Should().Be(StageStatus.Draft);
    }

    [Fact]
    public void Ready_phase_refuses_match_rules_until_it_returns_to_draft()
    {
        var (competition, final) = CreateDraftFinal(CompetitionStatus.Running);
        final.Prepare(_clock);
        var replacement = WithExtraTimeAndShootout(final.Regulation.MatchRules);
        var replace = () => ReplaceStageMatchRules.Execute(final, competition, replacement, _clock);

        replace.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);

        RevertToDraft.Execute(competition, final, [], _clock);
        replace();

        final.Regulation.MatchRules.Should().Be(replacement);
    }

    [Fact]
    public void Generated_draw_still_locks_draw_rules_but_not_match_rules()
    {
        var competition = CreateCompetition.Execute("drawn", _clock);
        var entries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var groups = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        ReplaceStageDrawRules.Execute(
            groups,
            groups.DrawsOf(),
            competition,
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        groups.ReplaceManualEntries(entries, _clock);
        var draw = CreateDraw.Execute(groups, groups.DrawsOf(), DrawResolutionKind.Group, _clock, [groups]);
        ConfigureDrawInputs.Execute(
            groups,
            groups.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(groups, DrawResolutionKind.Group),
            [groups]);
        GenerateDrawResolution.Execute(
            groups,
            groups.DrawsOf(),
            draw.Id,
            _clock,
            [groups],
            groupTargets: [.. groups.Groups.Select(group => group.Id)]);
        GoLive(competition, CompetitionStatus.Running);

        var replaceDraw = () => ReplaceStageDrawRules.Execute(
            groups,
            groups.DrawsOf(),
            competition,
            new DrawRules(DrawMode.Random),
            _clock);
        replaceDraw.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.DrawRulesReplaceBlockedAfterGenerate);

        var replacement = WithExtraTimeAndShootout(groups.Regulation.MatchRules);
        ReplaceStageMatchRules.Execute(groups, competition, replacement, _clock);
        groups.Regulation.MatchRules.Should().Be(replacement);
    }

    [Fact]
    public void Completed_competition_refuses_the_regulation_of_a_draft_phase()
    {
        var (competition, final) = CreateDraftFinal(CompetitionStatus.Running);
        competition.Complete(CompletionMode.Administrative, _clock);

        var replace = () => ReplaceStageMatchRules.Execute(
            final,
            competition,
            WithExtraTimeAndShootout(final.Regulation.MatchRules),
            _clock);

        replace.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CompetitionClosed);
    }

    private static MatchRules WithExtraTimeAndShootout(MatchRules source) =>
        new(source.Duration, source.AdministrativeResultPolicy, new ExtraTimePolicy(15, 2), new PenaltyShootoutPolicy(5));

    private (Competition Competition, Stage Final) CreateDraftFinal(CompetitionStatus liveStatus)
    {
        var competition = CreateCompetition.Execute("final", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var final = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Finale"), _clock);
        var index = 0;
        foreach (var slot in final.Slots.OrderBy(slot => slot.SlotKey, StringComparer.Ordinal))
        {
            final.ApplyResolvedEntry(slot.SlotKey, competition.Entries[index++].Id, _clock, ResolutionProvenance.Unverified());
        }

        GoLive(competition, liveStatus);
        return (competition, final);
    }

    private (Competition Competition, Stage League) CreateDraftLeague(CompetitionStatus liveStatus)
    {
        var competition = CreateCompetition.Execute("league", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var league = AddCompetitionStage.Execute(competition, StructureIntent.Championship("League"), _clock);
        GoLive(competition, liveStatus);
        return (competition, league);
    }

    private void GoLive(Competition competition, CompetitionStatus liveStatus)
    {
        competition.Prepare(_clock);
        competition.Start(_clock);
        if (liveStatus == CompetitionStatus.Suspended)
        {
            competition.Suspend(_clock);
        }
    }
}
