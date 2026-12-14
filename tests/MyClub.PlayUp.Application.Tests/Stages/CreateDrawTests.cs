// -----------------------------------------------------------------------
// <copyright file="CreateDrawTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CreateDrawTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 9, 23, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_without_draw_rules_is_rejected()
    {
        var competition = CreateCompetition.Execute("NoRules", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(e => e.Id)], _clock);

        var act = () => CreateDraw.Execute(stage, DrawResolutionKind.Slot, _clock, [stage]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DrawRulesRequired);
    }

    [Fact]
    public void Create_with_draw_rules_succeeds()
    {
        var competition = CreateCompetition.Execute("WithRules", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(e => e.Id)], _clock);
        ReplaceStageDrawRules.Execute(stage, new DrawRules(DrawMode.Random), _clock);

        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Slot, _clock, [stage]);

        draw.Status.Should().Be(DrawStatus.Draft);
        draw.Kind.Should().Be(DrawResolutionKind.Slot);
    }

    [Fact]
    public void Create_swiss_without_draw_rules_succeeds()
    {
        var competition = CreateCompetition.Execute("SwissNoRules", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(e => e.Id)], _clock);

        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, _clock, [stage]);

        draw.Kind.Should().Be(DrawResolutionKind.Swiss);
        draw.Status.Should().Be(DrawStatus.Draft);
    }

    [Fact]
    public void Create_second_non_cancelled_draw_is_rejected()
    {
        var competition = CreateCompetition.Execute("B-Q3a", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(e => e.Id)], _clock);
        ReplaceStageDrawRules.Execute(stage, new DrawRules(DrawMode.Random), _clock);

        CreateDraw.Execute(stage, DrawResolutionKind.Slot, _clock, [stage]);
        var act = () => CreateDraw.Execute(stage, DrawResolutionKind.Group, _clock, [stage]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NonCancelledDrawAlreadyExists);
    }
}
