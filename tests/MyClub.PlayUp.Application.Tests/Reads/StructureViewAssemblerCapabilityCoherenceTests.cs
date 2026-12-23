// -----------------------------------------------------------------------
// <copyright file="StructureViewAssemblerCapabilityCoherenceTests.cs" company="Stéphane ANDRE">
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

/// <summary>
/// Hub actions stay aligned with <see cref="Stage.Capabilities"/> plus competition construction rules.
/// </summary>
public sealed class StructureViewAssemblerCapabilityCoherenceTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    [InlineData(StageStatus.Suspended)]
    [InlineData(StageStatus.Completed)]
    public void Championship_hub_actions_follow_stage_capabilities(StageStatus status)
    {
        var competition = CreateCompetition.Execute("Capability hub", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        var stage = configured.Stage;
        Advance(stage, status);

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        var caps = stage.Capabilities;
        var constructing = competition.Status is not (CompetitionStatus.Running or CompetitionStatus.Suspended);

        var actions = hub.Actions ?? [];
        actions.Contains(StructureViewAssembler.ActionAddMatchday)
            .Should().Be(caps.CanEditStructure && constructing);
        actions.Contains(StructureViewAssembler.ActionReplaceMatchRules)
            .Should().Be(caps.CanEditStructure && constructing);
        actions.Contains(StructureViewAssembler.ActionReplaceManualEntries)
            .Should().Be(caps.CanEditOperationalAuthoring);
        actions.Contains(StructureViewAssembler.ActionRenameStage)
            .Should().Be(caps.CanRenameDisplayName);
        actions.Contains(StructureViewAssembler.ActionReplaceStandingRules)
            .Should().Be(caps.CanEditStandingRules && stage.Regulation.StandingRules is not null);
        if (status != StageStatus.Ready) return;
        caps.CanProduceMatches.Should().BeTrue();
        actions.Should().NotContain(StructureViewAssembler.ActionAddMatchday);
    }

    private void Advance(Stage stage, StageStatus status)
    {
        if (status == StageStatus.Draft)
        {
            return;
        }

        stage.Prepare(_clock);
        if (status == StageStatus.Ready)
        {
            return;
        }

        stage.Start(_clock, []);
        switch (status)
        {
            case StageStatus.Running:
                return;
            case StageStatus.Suspended:
                stage.Suspend(_clock);
                return;
            default:
                stage.Complete(_clock);
                break;
        }
    }
}
