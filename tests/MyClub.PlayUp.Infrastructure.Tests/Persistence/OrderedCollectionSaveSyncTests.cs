// -----------------------------------------------------------------------
// <copyright file="OrderedCollectionSaveSyncTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Infrastructure.Persistence.Repositories;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

public sealed class OrderedCollectionSaveSyncTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task SaveChanges_failure_restores_auto_detect_changes_enabledAsync()
    {
        var databaseName = Guid.NewGuid().ToString();
        var stageId = StageId.New();
        var competition = Competition.Create(new CompetitionName("League"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stageId, _clock);
        var id = competition.Id;

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            new CompetitionRepository(context).Add(competition);
            await ((IUnitOfWork)context).SaveChangesAsync();
        }

        await using (var context = PlayUpInMemory.CreateContext(databaseName))
        {
            var loadedWithoutHydration = await context.Set<Competition>()
                .SingleAsync(candidate => candidate.Id == id);

            context.ChangeTracker.AutoDetectChangesEnabled.Should().BeTrue();

            var act = async () => await ((IUnitOfWork)context).SaveChangesAsync();
            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*StageIds were not hydrated*");

            context.ChangeTracker.AutoDetectChangesEnabled.Should().BeTrue();
        }
    }
}
