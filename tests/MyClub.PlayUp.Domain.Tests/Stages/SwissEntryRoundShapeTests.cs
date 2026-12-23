// -----------------------------------------------------------------------
// <copyright file="SwissEntryRoundShapeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class SwissEntryRoundShapeTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(5, 2, "S5")]
    [InlineData(7, 3, "S7")]
    public void Odd_team_count_is_canonical_and_leaves_the_last_case_unpaired(
        int teamCount,
        int pairCount,
        string orphan)
    {
        var stage = Create(teamCount);

        CupBracketTopologyClassifier.Classify(stage).Should().Be(CupBracketTopologyKind.CanonicalComplete);
        var pairs = CupBracketTopologyClassifier.ExpectedCanonicalPairs(stage);
        pairs.Should().HaveCount(pairCount);
        pairs.SelectMany(pair => new[] { pair.SlotAKey, pair.SlotBKey }).Should().NotContain(orphan);
        EntryRoundShape.For(stage).OrphanSlotKey.Should().Be(orphan);
        CupCanonicalBracketPairRepairer.EnsureMissing(stage).Should().Be(0);

        CupEntryRoundStartRules.AppliesTo(stage).Should().BeTrue();
        CupEntryRoundStartRules.HasIncompletePlacement(stage).Should().BeTrue();
        CupEntryRoundStartRules.FirstEmptySwissCase(stage).Should().Be("S1");
        var start = () => CupEntryRoundStartRules.EnsureEntryRoundReady(stage, []);
        start.Should().Throw<DomainException>().Which.Message.Should().Contain("S1");

        var occupants = MaterializedOpponentCoherenceValidator.CopySlotOccupants(stage);
        var coherent = () => MaterializedOpponentCoherenceValidator.EnsureCupPairsCoherent(stage, occupants, []);
        coherent.Should().NotThrow();
    }

    private Stage Create(int teamCount)
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Swiss"),
            SampleRegulations.Standard(),
            _clock);
        stage.SetSwissSettings(new SwissSettings(3, teamCount));
        return stage;
    }
}
