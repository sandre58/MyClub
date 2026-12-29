// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorExclusiveWriteArchitectureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

/// <summary>
/// A'6 — every <see cref="MyClub.PlayUp.Application.Pipeline.UseCaseExecutor"/> write that calls
/// <c>SaveChangesAsync</c> must run under a competition lock envelope (or an explicit allow-list).
/// </summary>
public sealed class UseCaseExecutorExclusiveWriteArchitectureTests
{
    /// <summary>
    /// Ratchet: this count may only decrease when a REST lot lands and removes names from
    /// <see cref="PendingByLot"/> — never raise it; adding a pending name without removing another must fail CI.
    /// </summary>
    private const int ExpectedPendingByLotCount = 0;

    private static readonly string[] LockMarkers =
    [
        "ExecuteOnStageCompetitionAsync",
        "ExecuteOnMatchCompetitionAsync",
        "ExecuteOnCompetitionAsync",
        "unitOfWork.ExecuteExclusiveAsync"
    ];

    private static readonly HashSet<string> StableWriteAllowList =
    [
        "CreateCompetitionAsync",
        "GenerateScheduleAsync",
        "PreviewCascadeReplaceAsync",
        "PreviewResolutionReleaseAsync",
        "PreviewDefinitiveResolutionReleaseAsync",
        "PreviewDeletedSourceDefinitiveReleaseAsync"
    ];

    private static readonly HashSet<string> ReadsSurfaceAllowList =
    [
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

    /// <summary>Mutated in-source when a REST lot lands; empty keeps the ratchet at zero.</summary>
    [SuppressMessage("ReSharper", "CollectionNeverUpdated.Local", Justification = "It's assumed")]
    private static readonly HashSet<string> PendingByLot = [];

    private static readonly HashSet<string> Rest7PresentationMethods =
    [
        "UpdateCompetitionPresentationAsync",
        "SetCompetitionScheduleAsync",
        "UpdateEntryPresentationAsync",
        "RenameEntryAsync",
        "RemoveDeclaredMembersAsync",
        "AddDeclaredMemberAsync",
        "AddDeclaredMembersAsync",
        "RemoveDeclaredMemberAsync",
        "RenameDeclaredMemberAsync",
        "ReplaceRegulationAsync"
    ];

    private static readonly HashSet<string> Rest2LifecycleMethods =
    [
        "PrepareStageAsync",
        "StartStageAsync",
        "CompleteStageAsync",
        "RevertStageToDraftAsync",
        "SuspendStageAsync",
        "ResumeStageAsync",
        "RevertStageToReadyAsync"
    ];

    private static readonly HashSet<string> Rest1DrawMethods =
    [
        "PublishDrawAsync",
        "CancelDrawAsync"
    ];

    private static readonly HashSet<string> Rest3ScheduleMethods =
    [
        "GenerateNextRoundAsync",
        "ApplyScheduleAsync"
    ];

    private static readonly HashSet<string> Rest4StructureMethods =
    [
        "AddStageRoundAsync",
        "AddStageSlotAsync",
        "AddStageMatchdayAsync",
        "AddStageGroupAsync",
        "RenameStageAsync",
        "AddCompetitionStageAsync",
        "InsertCompetitionStageAsync",
        "SetCompetitionStageOrderAsync"
    ];

    private static readonly HashSet<string> Rest6LifecycleMethods =
    [
        "PrepareCompetitionAsync",
        "StartCompetitionAsync",
        "SuspendCompetitionAsync",
        "ResumeCompetitionAsync",
        "CompleteCompetitionAsync",
        "ArchiveCompetitionAsync",
        "AddEntryAsync"
    ];

    private static readonly HashSet<string> Rest5ReplaceMethods =
    [
        "ReplaceStageMatchGenerationFormatAsync",
        "ReplaceStageSwissSettingsAsync",
        "ReplaceStageProgressionRulesAsync",
        "ReplaceStageProgressionIntentsAsync",
        "ReplaceStageQualificationIntentsAsync",
        "ReplaceStageFinalRankingRulesAsync",
        "ReplaceStageStandingRulesAsync",
        "ReplaceStageMatchRulesAsync",
        "BindStageRegulationAsync",
        "ReplaceStageDrawRulesAsync",
        "ReplaceStageDefaultTieFormatAsync",
        "ReplaceRoundTieFormatAsync",
        "ApplyStageTieFormatEditsAsync"
    ];

    [Fact]
    public void Public_writes_either_use_competition_lock_or_are_explicitly_allowlisted()
    {
        PendingByLot.Count.Should().Be(
            ExpectedPendingByLotCount,
            "the pending list is a shrinking ratchet — adding a name without landing a REST lot must fail here");

        var sources = Directory.GetFiles(
            UseCaseExecutorPipelineMethodScanner.ResolvePipelineDirectory(),
            "UseCaseExecutor*.cs");

        var unlistedWrites = new List<string>();
        var readsViolations = new List<string>();
        var pendingStillUnlocked = new HashSet<string>(PendingByLot, StringComparer.Ordinal);
        var pendingExtraneous = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (methodName, fileName, body) in UseCaseExecutorPipelineMethodScanner.LoadPublicMethods())
        {
            var saves = body.Contains("SaveChangesAsync", StringComparison.Ordinal);
            if (fileName == "UseCaseExecutor.Reads.cs")
            {
                if (!ReadsSurfaceAllowList.Contains(methodName))
                {
                    readsViolations.Add($"unknown public surface on Reads: {methodName}");
                }

                if (saves)
                {
                    readsViolations.Add($"Reads must not persist: {methodName}");
                }

                continue;
            }

            if (!saves)
            {
                continue;
            }

            var locked = LockMarkers.Any(marker => body.Contains(marker, StringComparison.Ordinal));
            if (locked || StableWriteAllowList.Contains(methodName))
            {
                pendingStillUnlocked.Remove(methodName);
                continue;
            }

            if (PendingByLot.Contains(methodName))
            {
                continue;
            }

            unlistedWrites.Add($"{methodName} ({fileName})");
        }

        foreach (var name in pendingStillUnlocked.Where(name => !MethodExistsInSources(sources, name)))
        {
            pendingExtraneous.Add(name);
        }

        PendingByLot.Intersect(Rest2LifecycleMethods)
            .Should()
            .BeEmpty("REST-2 lifecycle writes must not appear on the pending list");

        PendingByLot.Intersect(Rest1DrawMethods)
            .Should()
            .BeEmpty("REST-1 PublishDraw / CancelDraw writes must not appear on the pending list");

        PendingByLot.Intersect(Rest3ScheduleMethods)
            .Should()
            .BeEmpty("REST-3 GenerateNextRound / ApplySchedule writes must not appear on the pending list");

        PendingByLot.Intersect(Rest4StructureMethods)
            .Should()
            .BeEmpty("REST-4 structure add / rename / reorder writes must not appear on the pending list");

        PendingByLot.Intersect(Rest5ReplaceMethods)
            .Should()
            .BeEmpty("REST-5 Replace* rules / intents / formats writes must not appear on the pending list");

        PendingByLot.Intersect(Rest6LifecycleMethods)
            .Should()
            .BeEmpty("REST-6 competition lifecycle and AddEntry writes must not appear on the pending list");

        PendingByLot.Intersect(Rest7PresentationMethods)
            .Should()
            .BeEmpty(
                "REST-7 presentation / members / regulation / backfill writes must not appear on the pending list");

        pendingExtraneous.Should().BeEmpty(
            "the pending list must only name methods that still exist and call SaveChangesAsync without a lock");

        readsViolations.Should().BeEmpty("UseCaseExecutor.Reads.cs must stay read-only with a closed method surface");

        unlistedWrites.Should().BeEmpty(
            "every saving public UseCaseExecutor command must use a competition lock or be on stable/pending lists");
    }

    private static bool MethodExistsInSources(IReadOnlyList<string> sources, string methodName) =>
        sources.Any(path => File.ReadAllText(path).Contains($" {methodName}(", StringComparison.Ordinal));
}
