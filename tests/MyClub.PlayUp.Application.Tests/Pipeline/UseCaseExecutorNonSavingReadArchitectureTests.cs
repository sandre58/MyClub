// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorNonSavingReadArchitectureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

/// <summary>
/// Non-persisting <see cref="MyClub.PlayUp.Application.Pipeline.UseCaseExecutor"/> operations must not take
/// competition locks or load tracked graphs meant for exclusive writes.
/// </summary>
public sealed class UseCaseExecutorNonSavingReadArchitectureTests
{
    private static readonly string[] LockMarkers =
    [
        "ExecuteOnStageCompetitionAsync",
        "ExecuteOnMatchCompetitionAsync",
        "ExecuteOnCompetitionAsync",
        "unitOfWork.ExecuteExclusiveAsync"
    ];

    private static readonly string[] TrackedLoadMarkers =
    [
        "ForUpdateAsync",
        "RequireStageAsync",
        "RequireCompetitionAsync",
        "LoadCompetitionStagesForUpdateAsync",
        "LoadCascadeForUpdateAsync"
    ];

    [Fact]
    public void Public_non_saving_commands_must_not_use_competition_lock()
    {
        var violations = FindNonSavingViolations(body =>
            LockMarkers.Any(marker => body.Contains(marker, StringComparison.Ordinal)));

        violations.Should().BeEmpty(
            "preview and proposal operations must not serialize writers without persisting");
    }

    [Fact]
    public void Public_non_saving_commands_must_not_load_tracked_graphs()
    {
        var violations = FindNonSavingViolations(body =>
            TrackedLoadMarkers.Any(marker => body.Contains(marker, StringComparison.Ordinal)));

        violations.Should().BeEmpty(
            "read-only operations must use ReadOnly repository methods instead of ForUpdate tracking");
    }

    private static List<string> FindNonSavingViolations(Func<string, bool> bodyViolates)
    {
        var violations = new List<string>();
        foreach (var (methodName, fileName, body) in UseCaseExecutorPipelineMethodScanner.LoadPublicMethods())
        {
            if (fileName == "UseCaseExecutor.Reads.cs" ||
                body.Contains("SaveChangesAsync", StringComparison.Ordinal))
            {
                continue;
            }

            if (bodyViolates(body))
            {
                violations.Add($"{methodName} ({fileName})");
            }
        }

        return violations;
    }
}
