// -----------------------------------------------------------------------
// <copyright file="EntryRulesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Rules;

public sealed class EntryRulesTests
{
    [Fact]
    public void Constructor_accepts_valid_bounds()
    {
        // Arrange & Act
        var rules = new EntryRules(2, 16);

        // Assert
        rules.MinimumTeams.Should().Be(2);
        rules.MaximumTeams.Should().Be(16);
    }

    [Fact]
    public void Constructor_accepts_maximum_teams_cap()
    {
        var rules = new EntryRules(2, EntryRules.MaxMaximumTeams);

        rules.MaximumTeams.Should().Be(256);
    }

    [Fact]
    public void Constructor_rejects_maximum_teams_above_cap()
    {
        var act = () => new EntryRules(2, EntryRules.MaxMaximumTeams + 1);

        var ex = act.Should().Throw<DomainException>().Which;
        ex.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
        ex.Message.Should().Contain("256");
    }

    [Fact]
    public void EnsureCupTreeFirstRoundFits_accepts_when_entry_slots_fit()
    {
        var rules = new EntryRules(2, 32);

        var act = () => rules.EnsureCupTreeFirstRoundFits(16);

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureCupTreeFirstRoundFits_rejects_when_entry_slots_exceed_maximum()
    {
        var rules = new EntryRules(2, 32);

        var act = () => rules.EnsureCupTreeFirstRoundFits(32);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [Fact]
    public void EnsureCupBracketSizeFits_accepts_when_bracket_fits()
    {
        var rules = new EntryRules(2, 32);
        var act = () => rules.EnsureCupBracketSizeFits(32);
        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureCupBracketSizeFits_rejects_when_bracket_exceeds_maximum()
    {
        var rules = new EntryRules(2, 32);
        var act = () => rules.EnsureCupBracketSizeFits(64);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(8, 4)]
    public void Constructor_rejects_invalid_bounds(int min, int max)
    {
        // Arrange & Act
        var act = () => new EntryRules(min, max);

        // Assert
        act.Should().Throw<DomainException>().Which.Code.Should().Be(RulesErrorCodes.EntryRulesInvalid);
    }
}
