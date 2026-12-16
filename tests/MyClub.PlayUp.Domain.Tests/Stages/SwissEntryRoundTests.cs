// -----------------------------------------------------------------------
// <copyright file="SwissEntryRoundTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class SwissEntryRoundTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(257)]
    public void TeamCount_outside_bounds_is_refused(int teamCount)
    {
        var act = () => new SwissSettings(3, teamCount);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SwissSettingsInvalid);
    }

    [Fact]
    public void TeamCount_above_competition_maximum_is_entry_rules_invalid()
    {
        var stage = CreateSwiss();
        var rules = new EntryRules(minimumTeams: 2, maximumTeams: 8);

        var act = () => stage.SetSwissSettings(new SwissSettings(3, teamCount: 9), rules);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
        stage.SwissSettings!.TeamCount.Should().BeNull();
        stage.Slots.Should().BeEmpty();
    }

    [Fact]
    public void Even_team_count_builds_cases_and_pairs()
    {
        var stage = CreateSwiss();

        stage.SetSwissSettings(new SwissSettings(3, teamCount: 8));

        stage.Slots.Select(slot => slot.SlotKey).Should().Equal("S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8");
        stage.BracketPairs.Should().HaveCount(4);
        stage.BracketPairs[0].PairKey.Should().Be("P1");
        stage.BracketPairs[0].SlotAKey.Should().Be("S1");
        stage.BracketPairs[0].SlotBKey.Should().Be("S2");
        stage.BracketPairs[3].PairKey.Should().Be("P4");
        stage.BracketPairs[3].SlotAKey.Should().Be("S7");
        stage.BracketPairs[3].SlotBKey.Should().Be("S8");
        stage.Slots.Should().OnlyContain(slot => slot.EntryId == null);
    }

    [Fact]
    public void Odd_team_count_leaves_the_last_case_out_of_every_pair()
    {
        var stage = CreateSwiss();

        stage.SetSwissSettings(new SwissSettings(3, teamCount: 5));

        stage.Slots.Select(slot => slot.SlotKey).Should().Equal("S1", "S2", "S3", "S4", "S5");
        stage.BracketPairs.Should().HaveCount(2);
        stage.BracketPairs.SelectMany(pair => new[] { pair.SlotAKey, pair.SlotBKey })
            .Should()
            .NotContain("S5");
    }

    [Fact]
    public void Minimum_team_count_builds_one_pair()
    {
        var stage = CreateSwiss();

        stage.SetSwissSettings(new SwissSettings(1, teamCount: SwissEntryRound.MinimumTeamCount));

        stage.Slots.Select(slot => slot.SlotKey).Should().Equal("S1", "S2");
        stage.BracketPairs.Should().ContainSingle();
        stage.BracketPairs[0].PairKey.Should().Be(SwissEntryRound.PairKey(1));
        stage.SwissSettings!.RoundCount.Should().Be(1);
    }

    [Fact]
    public void Changing_team_count_outside_rebuild_is_refused_and_changes_nothing()
    {
        var stage = CreateSwiss();
        stage.SetSwissSettings(new SwissSettings(3, teamCount: 4));

        var act = () => stage.SetSwissSettings(new SwissSettings(3, teamCount: 6));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        stage.SwissSettings!.TeamCount.Should().Be(4);
        stage.SwissSettings.RoundCount.Should().Be(3);
        stage.Slots.Should().HaveCount(4);
        stage.BracketPairs.Should().HaveCount(2);
    }

    [Fact]
    public void Round_count_stays_editable_in_draft_and_keeps_the_team_count()
    {
        var stage = CreateSwiss();
        stage.SetSwissSettings(new SwissSettings(3, teamCount: 4));

        stage.SetSwissSettings(new SwissSettings(5));

        stage.SwissSettings!.RoundCount.Should().Be(5);
        stage.SwissSettings.TeamCount.Should().Be(4);
        stage.Slots.Should().HaveCount(4);
    }

    [Fact]
    public void Install_on_a_ready_stage_fills_cases_without_opening_structure()
    {
        var stage = CreateSwiss();
        stage.Prepare(_clock);
        var home = EntryId.New();
        var away = EntryId.New();

        stage.InstallSwissEntryRound(
            teamCount: 2,
            occupants: new Dictionary<string, EntryId>
            {
                ["S1"] = home,
                ["S2"] = away,
            },
            fixtureLinks: null);

        stage.Status.Should().Be(StageStatus.Ready);
        stage.SwissSettings!.TeamCount.Should().Be(2);
        stage.FindSlot("S1")!.EntryId.Should().Be(home);
        stage.FindSlot("S2")!.EntryId.Should().Be(away);
        stage.BracketPairs.Should().ContainSingle();
    }

    [Fact]
    public void Install_replayed_keeps_the_same_cases()
    {
        var stage = CreateSwiss();
        var home = EntryId.New();
        stage.InstallSwissEntryRound(
            2,
            new Dictionary<string, EntryId> { ["S1"] = home },
            null);

        stage.InstallSwissEntryRound(
            2,
            new Dictionary<string, EntryId> { ["S1"] = home },
            null);

        stage.Slots.Should().HaveCount(2);
        stage.FindSlot("S1")!.EntryId.Should().Be(home);
        stage.FindSlot("S2")!.EntryId.Should().BeNull();
        stage.BracketPairs.Should().ContainSingle();
    }

    private Stage CreateSwiss()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Swiss"),
            SampleRegulations.Standard(),
            _clock);
        stage.SetSwissSettings(new SwissSettings(3));
        return stage;
    }
}
