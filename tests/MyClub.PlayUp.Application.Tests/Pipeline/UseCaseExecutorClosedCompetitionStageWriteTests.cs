// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorClosedCompetitionStageWriteTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

/// <summary>
/// Every stage write refuses an archived competition. A completed competition only accepts a stage rename.
/// </summary>
public sealed class UseCaseExecutorClosedCompetitionStageWriteTests
{
    private const string Closed = ApplicationErrorCodes.CompetitionClosed;
    private const string Consequence = ApplicationErrorCodes.ConsequenceOperationNotAllowed;
    private const string Structure = ApplicationErrorCodes.StructureNotMutable;

    private static readonly Dictionary<string, StageWrite> StageWrites = new()
    {
        ["ConfigureStructureAsync"] = new StageWrite(Structure, w => w.Executor.ConfigureStructureAsync(w.Competition.Id, StructureIntent.Championship())),
        ["AddCompetitionStageAsync"] = new StageWrite(Structure, w => w.Executor.AddCompetitionStageAsync(w.Competition.Id, StructureIntent.Championship())),
        ["InsertCompetitionStageAsync"] = new StageWrite(Structure, w => w.Executor.InsertCompetitionStageAsync(w.Competition.Id, StructureIntent.Championship(), w.League.Id, StageInsertPosition.After)),
        ["SetCompetitionStageOrderAsync"] = new StageWrite(Structure, w => w.Executor.SetCompetitionStageOrderAsync(w.Competition.Id, [.. w.Competition.StageIds])),
        ["RebuildStageStructureAsync"] = new StageWrite(Structure, w => w.Executor.RebuildStageStructureAsync(w.League.Id, (_, _) => StructureIntent.Championship())),
        ["RemoveCompetitionStageAsync"] = new StageWrite(Structure, w => w.Executor.RemoveCompetitionStageAsync(w.Competition.Id, w.League.Id)),
        ["ReplaceCupShapeAsync"] = new StageWrite(Structure, w => w.Executor.ReplaceCupShapeAsync(w.Cup.Id, 2, false)),
        ["AddStageRoundAsync"] = new StageWrite(Closed, w => w.Executor.AddStageRoundAsync(w.League.Id, "Round", null, null)),
        ["AddStageSlotAsync"] = new StageWrite(Closed, w => w.Executor.AddStageSlotAsync(w.League.Id, SlotKey.Create("S1"))),
        ["AddStageMatchdayAsync"] = new StageWrite(Closed, w => w.Executor.AddStageMatchdayAsync(w.League.Id, null)),
        ["AddStageGroupAsync"] = new StageWrite(Closed, w => w.Executor.AddStageGroupAsync(w.League.Id, "G")),
        ["ReplaceStageMatchGenerationFormatAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageMatchGenerationFormatAsync(w.League.Id, MatchGenerationFormat.DoubleRoundRobin)),
        ["ReplaceStageSwissSettingsAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageSwissSettingsAsync(w.Swiss.Id, 3)),
        ["ReplaceStageStandingRulesAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageStandingRulesAsync(w.League.Id, new StandingRules(new PointsPolicy(2, 1, 0), [RankingCriterion.Points]))),
        ["ReplaceStageMatchRulesAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageMatchRulesAsync(w.League.Id, w.Competition.Regulation.MatchRules)),
        ["BindStageRegulationAsync"] = new StageWrite(Closed, w => w.Executor.BindStageRegulationAsync(w.League.Id, "Match")),
        ["ReplaceStageDrawRulesAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageDrawRulesAsync(w.League.Id, null)),
        ["ReplaceStageDefaultTieFormatAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageDefaultTieFormatAsync(w.Cup.Id, null)),
        ["ReplaceRoundTieFormatAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceRoundTieFormatAsync(w.Cup.Id, w.Cup.Rounds[0].Id, null)),
        ["ApplyStageTieFormatEditsAsync"] = new StageWrite(Closed, w => w.Executor.ApplyStageTieFormatEditsAsync(w.Cup.Id, null, true, [])),
        ["ReplaceStageProgressionRulesAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageProgressionRulesAsync(w.Cup.Id, null)),
        ["ReplaceStageProgressionIntentsAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageProgressionIntentsAsync(w.Cup.Id, null)),
        ["ReplaceStageQualificationIntentsAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageQualificationIntentsAsync(w.League.Id, null)),
        ["ReplaceStageFinalRankingRulesAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageFinalRankingRulesAsync(w.Cup.Id, null)),
        ["RenameStageAsync"] = new StageWrite(Closed, w => w.Executor.RenameStageAsync(w.League.Id, "Renamed")),
        ["PrepareStageAsync"] = new StageWrite(Closed, w => w.Executor.PrepareStageAsync(w.League.Id)),
        ["StartStageAsync"] = new StageWrite(Closed, w => w.Executor.StartStageAsync(w.League.Id)),
        ["CompleteStageAsync"] = new StageWrite(Closed, w => w.Executor.CompleteStageAsync(w.League.Id)),
        ["RevertStageToDraftAsync"] = new StageWrite(Closed, w => w.Executor.RevertStageToDraftAsync(w.League.Id)),
        ["RevertStageToReadyAsync"] = new StageWrite(Closed, w => w.Executor.RevertStageToReadyAsync(w.League.Id)),
        ["SuspendStageAsync"] = new StageWrite(Closed, w => w.Executor.SuspendStageAsync(w.League.Id)),
        ["ResumeStageAsync"] = new StageWrite(Closed, w => w.Executor.ResumeStageAsync(w.League.Id)),
        ["AssignEntryToSlotAsync"] = new StageWrite(Closed, w => w.Executor.AssignEntryToSlotAsync(w.Cup.Id, SlotKey.Create("S1"), EntryId.New(), null)),
        ["ClearSlotAssignmentAsync"] = new StageWrite(Closed, w => w.Executor.ClearSlotAssignmentAsync(w.Cup.Id, SlotKey.Create("S1"), null)),
        ["AssignEntryToGroupAsync"] = new StageWrite(Closed, w => w.Executor.AssignEntryToGroupAsync(w.League.Id, GroupId.New(), EntryId.New())),
        ["ClearEntryFromGroupAsync"] = new StageWrite(Closed, w => w.Executor.ClearEntryFromGroupAsync(w.League.Id, GroupId.New(), EntryId.New())),
        ["ReplaceEntryInGroupAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceEntryInGroupAsync(w.League.Id, GroupId.New(), EntryId.New(), EntryId.New())),
        ["AssignEntriesToGroupAsync"] = new StageWrite(Closed, w => w.Executor.AssignEntriesToGroupAsync(w.League.Id, GroupId.New(), [EntryId.New()])),
        ["SetGroupEntriesAsync"] = new StageWrite(Closed, w => w.Executor.SetGroupEntriesAsync(w.League.Id, GroupId.New(), [], null)),
        ["SetGroupCapacityAsync"] = new StageWrite(Closed, w => w.Executor.SetGroupCapacityAsync(w.League.Id, GroupId.New(), 4)),
        ["ReplaceStageManualEntriesAsync"] = new StageWrite(Closed, w => w.Executor.ReplaceStageManualEntriesAsync(w.League.Id, [])),
        ["CreateDrawAsync"] = new StageWrite(Closed, w => w.Executor.CreateDrawAsync(w.League.Id, DrawResolutionKind.Group)),
        ["ConfigureDrawInputsAsync"] = new StageWrite(Closed, w => w.Executor.ConfigureDrawInputsAsync(w.League.Id, DrawId.New())),
        ["GenerateDrawAsync"] = new StageWrite(Closed, w => w.Executor.GenerateDrawAsync(w.League.Id, DrawId.New())),
        ["PublishDrawAsync"] = new StageWrite(Closed, w => w.Executor.PublishDrawAsync(w.League.Id, DrawId.New())),
        ["PublishAndApplyDrawAsync"] = new StageWrite(Closed, w => w.Executor.PublishAndApplyDrawAsync(w.League.Id, DrawId.New())),
        ["ApplyDrawAsync"] = new StageWrite(Closed, w => w.Executor.ApplyDrawAsync(w.League.Id, DrawId.New())),
        ["RedoDrawAsync"] = new StageWrite(Closed, w => w.Executor.RedoDrawAsync(w.League.Id, DrawId.New())),
        ["CancelDrawAsync"] = new StageWrite(Closed, w => w.Executor.CancelDrawAsync(w.League.Id, DrawId.New())),
        ["ReleaseDrawAlignedPlacementsAsync"] = new StageWrite(Closed, w => w.Executor.ReleaseDrawAlignedPlacementsAsync(w.League.Id, DrawId.New())),
        ["MaterializeMatchesAsync"] = new StageWrite(Structure, w => w.Executor.MaterializeMatchesAsync(w.League.Id)),
        ["MaterializeCupFromOccupiedSlotsAsync"] = new StageWrite(Structure, w => w.Executor.MaterializeCupFromOccupiedSlotsAsync(w.Cup.Id, null)),
        ["DematerializePhaseAsync"] = new StageWrite(Structure, w => w.Executor.DematerializePhaseAsync(w.League.Id), "lifecycle"),
        ["GenerateNextRoundAsync"] = new StageWrite(ApplicationErrorCodes.SwissRoundGenerationFailure, w => w.Executor.GenerateNextRoundAsync(w.Swiss.Id), SwissGenerateNextRoundBlockers.CompetitionLifecycleBlocked),
        ["ApplyScheduleAsync"] = new StageWrite(Closed, w => w.Executor.ApplyScheduleAsync(w.League.Id, [], [])),
        ["ApplyProgressionOutcomeAsync"] = new StageWrite(Consequence, w => w.Executor.ApplyProgressionOutcomeAsync(w.Cup.Id, FixtureId.New())),
        ["ApplyQualificationAsync"] = new StageWrite(Consequence, w => w.Executor.ApplyQualificationAsync(w.League.Id)),
        ["ConfirmCascadeReplaceAsync"] = new StageWrite(Consequence, w => w.Executor.ConfirmCascadeReplaceAsync(w.Cup.Id, null!, "v")),
        ["ConfirmResolutionReleaseAsync"] = new StageWrite(Consequence, w => w.Executor.ConfirmResolutionReleaseAsync(w.Cup.Id, null!, "v")),
        ["ConfirmDefinitiveResolutionReleaseAsync"] = new StageWrite(Consequence, w => w.Executor.ConfirmDefinitiveResolutionReleaseAsync(w.League.Id, null, "v", [])),
        ["ConfirmDeletedSourceDefinitiveReleaseAsync"] = new StageWrite(Consequence, w => w.Executor.ConfirmDeletedSourceDefinitiveReleaseAsync(w.League.Id, "v", []))
    };

    /// <summary>Reads, previews, competition and entry commands, and match commands.</summary>
    private static readonly HashSet<string> NotStageWrites =
    [
        "CreateCompetitionAsync",
        "PrepareCompetitionAsync",
        "StartCompetitionAsync",
        "SuspendCompetitionAsync",
        "ResumeCompetitionAsync",
        "CompleteCompetitionAsync",
        "ArchiveCompetitionAsync",
        "UpdateCompetitionPresentationAsync",
        "SetCompetitionScheduleAsync",
        "ReplaceRegulationAsync",
        "AddEntryAsync",
        "RenameEntryAsync",
        "UpdateEntryPresentationAsync",
        "WithdrawEntryAsync",
        "WithdrawEntriesAsync",
        "DeleteEntryAsync",
        "DeleteEntriesAsync",
        "AddDeclaredMemberAsync",
        "AddDeclaredMembersAsync",
        "RenameDeclaredMemberAsync",
        "RemoveDeclaredMemberAsync",
        "RemoveDeclaredMembersAsync",
        "StartMatchAsync",
        "FinishMatchAsync",
        "FinishMatchFromEntryAsync",
        "CorrectMatchResultAsync",
        "CorrectMatchResultFromEntryAsync",
        "AddDeclaredParticipationAsync",
        "RemoveDeclaredParticipationAsync",
        "ChangeDeclaredParticipationCompositionStatusAsync",
        "SetDeclaredParticipationJerseyNumberAsync",
        "SetRunningScoreAsync",
        "RecordGoalAsync",
        "CorrectRecordedGoalAsync",
        "RemoveRecordedGoalAsync",
        "RecordSubstitutionAsync",
        "CorrectRecordedSubstitutionAsync",
        "RemoveRecordedSubstitutionAsync",
        "RecordDisciplinaryEventAsync",
        "CorrectRecordedDisciplinaryEventAsync",
        "RemoveRecordedDisciplinaryEventAsync",
        "PreviewCascadeReplaceAsync",
        "PreviewResolutionReleaseAsync",
        "PreviewDefinitiveResolutionReleaseAsync",
        "PreviewDeletedSourceDefinitiveReleaseAsync",
        "GenerateScheduleAsync",
        "GetSwissNextRoundPreviewAsync",
        "GetStructureViewAsync",
        "ListCompetitionsAsync",
        "GetWorkspaceSummaryAsync",
        "GetNeedsAttentionAsync",
        "GetOverviewViewAsync",
        "GetConsultationAsync",
        "GetMatchHubViewAsync",
        "GetCompetitionDetailAsync",
        "GetStageOverviewAsync",
        "GetStageSchematicAsync",
        "ListMatchesByStageAsync",
        "GetMatchDetailAsync"
    ];

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero));

    public static TheoryData<string> ArchivedWrites() => [.. StageWrites.Keys];

    public static TheoryData<string> CompletedRefusedWrites() =>
        [.. StageWrites.Keys.Where(name => name != "RenameStageAsync")];

    [Fact]
    public void Every_executor_command_is_classified()
    {
        var commands = typeof(UseCaseExecutor)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(method => typeof(Task).IsAssignableFrom(method.ReturnType))
            .Select(method => method.Name)
            .Distinct();

        commands.Should().BeEquivalentTo(StageWrites.Keys.Concat(NotStageWrites));
    }

    [Theory]
    [MemberData(nameof(ArchivedWrites))]
    public Task Archived_competition_refuses_stage_writeAsync(string command) =>
        AssertRefusedAsync(command, CompetitionStatus.Archived);

    [Theory]
    [MemberData(nameof(CompletedRefusedWrites))]
    public Task Completed_competition_refuses_stage_writeAsync(string command) =>
        AssertRefusedAsync(command, CompetitionStatus.Completed);

    [Fact]
    public async Task Completed_competition_accepts_stage_renameAsync()
    {
        var world = CreateWorld(CompetitionStatus.Completed);

        await StageWrites["RenameStageAsync"].Run(world);

        world.League.Name.Value.Should().Be("Renamed");
        world.UnitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("ReplaceStageStandingRulesAsync", StageStatus.Completed, StageErrorCodes.StandingRulesLocked)]
    [InlineData("ReplaceStageStandingRulesAsync", StageStatus.Running, Closed)]
    [InlineData("ReplaceStageMatchRulesAsync", StageStatus.Running, StageErrorCodes.StructureLocked)]
    [InlineData("BindStageRegulationAsync", StageStatus.Running, StageErrorCodes.StructureLocked)]
    [InlineData("ReplaceStageDrawRulesAsync", StageStatus.Running, StageErrorCodes.StructureLocked)]
    [InlineData("ReplaceStageDefaultTieFormatAsync", StageStatus.Running, StageErrorCodes.StructureLocked)]
    [InlineData("ApplyStageTieFormatEditsAsync", StageStatus.Running, StageErrorCodes.StructureLocked)]
    [InlineData("ReplaceStageFinalRankingRulesAsync", StageStatus.Completed, Structure)]
    [InlineData("ReplaceStageQualificationIntentsAsync", StageStatus.Running, Structure)]
    [InlineData("RenameStageAsync", StageStatus.Completed, StageErrorCodes.DisplayNameLocked)]
    public async Task Stage_status_refusal_keeps_its_code_on_an_archived_competitionAsync(
        string command,
        StageStatus stageStatus,
        string expectedCode)
    {
        // Cup commands run against the championship, which can leave Draft without filled entry places.
        var created = CreateWorld(CompetitionStatus.Archived);
        var world = created with { Cup = created.League };
        var target = world.League;
        target.Prepare(_clock);
        target.Start(_clock, []);
        if (stageStatus == StageStatus.Completed)
        {
            CompleteStage.Execute(target, [], _clock);
        }

        var act = () => StageWrites[command].Run(world);

        var failure = (await act.Should().ThrowAsync<Exception>()).Which;
        var code = failure is DomainException domain ? domain.Code : ((ApplicationFailureException)failure).Code;
        code.Should().Be(expectedCode);
        world.UnitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private async Task AssertRefusedAsync(string command, CompetitionStatus status)
    {
        var write = StageWrites[command];
        var world = CreateWorld(status);

        var act = () => write.Run(world);

        var failure = (await act.Should().ThrowAsync<ApplicationFailureException>()).Which;
        failure.Code.Should().Be(write.Code);
        failure.Message.Should().Contain(write.Reason ?? status.ToString());
        world.UnitOfWork.Verify(uow => uow.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// A closed competition whose stages are still Draft, so the refusal comes from the competition.
    /// The Swiss stage already has its first matchday, which the next-round command requires.
    /// </summary>
    private World CreateWorld(CompetitionStatus status)
    {
        var competition = CreateCompetition.Execute("Closed", _clock);
        var league = ConfigureStructure
            .Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty)
            .Stage;
        var cup = AddCompetitionStage.Execute(competition, StructureIntent.CupTree(2, 2, false), _clock);
        var swiss = AddCompetitionStage.Execute(competition, StructureIntent.Swiss(3, 8), _clock);
        swiss.AddMatchday(1, _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        competition.Prepare(_clock);
        StartCompetition.Execute(competition, _clock);
        competition.Complete(CompletionMode.Administrative, _clock);
        if (status == CompetitionStatus.Archived)
        {
            competition.Archive(_clock);
        }

        Stage[] all = [league, cup, swiss];
        var stages = new Mock<IStageRepository>().WithDraws();
        foreach (var stage in all)
        {
            stages.Setup(r => r.GetCompetitionIdReadOnlyAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(competition.Id);
            stages.Setup(r => r.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(stage);
        }

        stages.Setup(r => r.GetByIdsForUpdateAsync(It.IsAny<IReadOnlyList<StageId>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(all);

        var matches = new Mock<IMatchRepository> { DefaultValue = DefaultValue.Mock };
        matches.Setup(r => r.ListByStageForUpdateAsync(It.IsAny<StageId>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var competitions = new Mock<ICompetitionRepository>();
        competitions.Setup(r => r.GetByIdForUpdateAsync(competition.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(competition);

        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.Setup(u => u.ExecuteExclusiveAsync(
                It.IsAny<CompetitionId>(),
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns((CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) => write(token));

        var executor = new UseCaseExecutor(
            stages.Object,
            matches.Object,
            competitions.Object,
            unitOfWork.Object,
            _clock,
            AlwaysExistingMedia.Instance,
            VersionSevenIdentityGenerator.Instance,
            new SystemRandomSource(),
            NullLogger<UseCaseExecutor>.Instance);

        return new World(executor, unitOfWork, competition, league, cup, swiss);
    }

    private sealed record World(
        UseCaseExecutor Executor,
        Mock<IUnitOfWork> UnitOfWork,
        Competition Competition,
        Stage League,
        Stage Cup,
        Stage Swiss);

    private sealed record StageWrite(string Code, Func<World, Task> Run, string? Reason = null);
}
