// -----------------------------------------------------------------------
// <copyright file="AssignSwissDrawCaseTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class AssignSwissDrawCaseTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Manual_assign_on_random_draft_forks_manual_line()
    {
        var (competition, stage) = CreateReadySwiss();
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, _clock, [stage]);
        ConfigureDrawInputs.Execute(stage, draw.Id, DrawInputsFactory.CreateSwiss(competition, stage), [stage]);
        GenerateSwissDrawResolution.Execute(competition, stage, draw.Id, _clock, [stage], seed: 1);
        var randomDraw = SwissRoundOneDrawSupport.TryGetActiveSwissDraw(stage)!;
        var randomDrawId = randomDraw.Id;
        var firstCase = SwissDrawCaseKey.EnumerateForEntryCount(4)[0].Value;
        var expected = randomDraw.TryGetSwissCaseEntry(firstCase);
        var usedElsewhere = randomDraw.Resolution.SwissCases
            .Where(assignment => !string.Equals(assignment.CaseKey, firstCase, StringComparison.OrdinalIgnoreCase))
            .Where(assignment => assignment.EntryId is not null)
            .Select(assignment => assignment.EntryId!.Value)
            .ToHashSet();
        var entry = stage.CompositionEntries
            .Select(row => row.EntryId)
            .First(candidate => !usedElsewhere.Contains(candidate));

        AssignSwissDrawCase.Execute(
            competition,
            stage,
            randomDrawId,
            firstCase,
            entry,
            expectedEntryId: expected,
            [stage],
            _clock);

        var active = SwissRoundOneDrawSupport.TryGetActiveSwissDraw(stage)!;
        active.Id.Should().NotBe(randomDrawId);
        active.Resolution.SwissMetadata!.Origin.Should().Be(SwissDrawOrigin.Manual);
        stage.GetDraw(randomDrawId).Status.Should().Be(DrawStatus.Cancelled);
        active.TryGetSwissCaseEntry(firstCase).Should().Be(entry);
        foreach (var assignment in randomDraw.Resolution.SwissCases)
        {
            if (string.Equals(assignment.CaseKey, firstCase, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            active.TryGetSwissCaseEntry(assignment.CaseKey).Should().Be(assignment.EntryId);
        }
    }

    [Fact]
    public void Assign_duplicate_entry_is_rejected()
    {
        var (competition, stage) = CreateReadySwiss();
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Swiss, _clock, [stage]);
        ConfigureDrawInputs.Execute(stage, draw.Id, DrawInputsFactory.CreateSwiss(competition, stage), [stage]);
        var cases = SwissDrawCaseKey.EnumerateForEntryCount(4);
        var entry = stage.CompositionEntries[0].EntryId;
        var shell = SwissDrawGenerator.CreateEmptyManualShell(4, _clock.UtcNow);
        stage.RecordDrawResolution(draw.Id, DrawResolution.ResolvedSwiss(shell.Cases, shell.Metadata), _clock);
        AssignSwissDrawCase.Execute(
            competition,
            stage,
            draw.Id,
            cases[0].Value,
            entry,
            null,
            [stage],
            _clock);

        var act = () => AssignSwissDrawCase.Execute(
            competition,
            stage,
            draw.Id,
            cases[1].Value,
            entry,
            null,
            [stage],
            _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.SwissDrawPairingInvalid);
    }

    private (Competition Competition, Stage Stage) CreateReadySwiss()
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(e => e.Id)], _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        return (competition, stage);
    }
}
