// -----------------------------------------------------------------------
// <copyright file="StageDrawsPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Collection("postgres")]
[Trait("Category", "Integration")]
public sealed class StageDrawsPersistenceTests(PostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Draws_reload_in_creation_order_and_are_deleted_with_their_stageAsync()
    {
        StageId stageId;
        List<DrawId> drawIds = [];

        using (var scope = fixture.CreateScope())
        {
            var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
            scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().Add(competition);
            var stage = Stage.Create(competition.Id, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
            var draws = new StageDraws(stage.Id);
            for (var i = 0; i < 2; i++)
            {
                var cancelled = StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock);
                StageDrawService.CancelDraw(stage, draws, cancelled.Id, _clock);
                drawIds.Add(cancelled.Id);
            }

            drawIds.Add(StageDrawService.CreateDraw(stage, draws, DrawResolutionKind.Slot, _clock).Id);
            stageId = stage.Id;
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();

            var stageDrawsRepository = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
            var stageDraws = scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>();
            stages.Add(stage);
            stageDrawsRepository.AddDraws(draws);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>()
                .FindDrawsForUpdateAsync(stageId);
            loaded.Should().NotBeNull();
            loaded.Draws.Select(draw => draw.Id).Should().Equal(drawIds);
        }

        using (var scope = fixture.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            context.Remove(await context.Set<Stage>().SingleAsync(candidate => candidate.Id == stageId));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            (await context.Set<StageDraws>().AnyAsync(draws => draws.Id == stageId)).Should().BeFalse();
            (await context.Set<Draw>().AnyAsync(draw => drawIds.Contains(draw.Id))).Should().BeFalse();
        }
    }
}
