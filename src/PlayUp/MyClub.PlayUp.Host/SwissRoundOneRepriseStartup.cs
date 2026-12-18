// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneRepriseStartup.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using Serilog;

namespace MyClub.PlayUp.Host;

/// <summary>
/// Runs the Swiss entry-round reprise after the process is built and before it listens.
/// Skipped while EF Core design-time tools are executing this entry point.
/// </summary>
internal static class SwissRoundOneRepriseStartup
{
    internal static bool IsEfDesignTime() =>
        AppDomain.CurrentDomain.GetAssemblies().Any(assembly =>
            string.Equals(
                assembly.GetName().Name,
                "Microsoft.EntityFrameworkCore.Design",
                StringComparison.Ordinal));

    internal static async Task ApplyAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        await using var scope = services.CreateAsyncScope();
        var report = await SwissRoundOneReprise.ApplyAsync(
            scope.ServiceProvider.GetRequiredService<ICompetitionRepository>(),
            scope.ServiceProvider.GetRequiredService<IStageRepository>(),
            scope.ServiceProvider.GetRequiredService<IMatchRepository>(),
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            cancellationToken).ConfigureAwait(false);

        Log.Information(
            "Swiss round-one reprise readyWithoutRoundOne={ReadyWithoutRoundOne} readyEven={ReadyWithEvenRoundOne} readyOdd={ReadyWithOddRoundOne} runningUnplayed={RunningRoundOneUnplayed} runningLater={RunningLaterRoundsPlayed} suspended={Suspended} withdrawn={RoundOneContainsWithdrawn} entriesExceedRound={RootEntriesExceedRoundOne} nonRoot={NonRoot} nonRootWithoutTeamCount={NonRootLeftWithoutTeamCount} completed={Completed} qualificationRelations={QualificationRelations} leftWithoutTeamCount={LeftWithoutTeamCount} installed={Installed} directAssignmentsWithoutOccupant={DirectAssignmentsWithoutOccupant} runningCompositionSlotGaps={RunningCompositionSlotGaps} swissSlotPaths={SwissSlotPaths} orphanCupSlotPaths={OrphanCupSlotPaths} progressionRelations={ProgressionRelations}",
            report.ReadyWithoutRoundOne,
            report.ReadyWithEvenRoundOne,
            report.ReadyWithOddRoundOne,
            report.RunningRoundOneUnplayed,
            report.RunningLaterRoundsPlayed,
            report.Suspended,
            report.RoundOneContainsWithdrawn,
            report.RootEntriesExceedRoundOne,
            report.NonRoot,
            report.NonRootLeftWithoutTeamCount,
            report.Completed,
            report.QualificationRelations,
            report.LeftWithoutTeamCount,
            report.Installed,
            report.DirectAssignmentsWithoutOccupant,
            report.RunningCompositionSlotGaps,
            report.SwissSlotPaths,
            report.OrphanCupSlotPaths,
            report.ProgressionRelations);
    }
}
