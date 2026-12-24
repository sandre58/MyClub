// -----------------------------------------------------------------------
// <copyright file="StageReadOnlyOrderPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Collection("postgres")]
[Trait("Category", "Integration")]
public sealed class StageReadOnlyOrderPersistenceTests(PostgresFixture fixture)
{
    private const int ChampionshipTeamCount = 16;

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    [SuppressMessage("ReSharper", "EntityFramework.ClientSideDbFunctionCall", Justification = "Shadow FK projection in integration test")]
    public async Task GetByIdReadOnly_championship_matchdays_and_fixtures_follow_persisted_sort_orderAsync()
    {
        StageId stageId;

        using (var scope = fixture.CreateScope())
        {
            var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var competition = Competition.Create(new CompetitionName("Ligue 16"), SampleRegulations.Standard(), _clock);
            for (var index = 1; index <= ChampionshipTeamCount; index++)
            {
                AddEntry.Execute(competition, $"Team {index:D2}", _clock);
            }

            competitions.Add(competition);

            var configured = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Championship(),
                _clock,
                [],
                new Dictionary<StageId, StageDraws>());
            stageId = configured.Stage.Id;
            stages.Add(configured.Stage);

            StageLifecycleTestSupport.EnsureReadyForMaterialize(
                competition,
                configured.Stage,
                new Dictionary<StageId, StageDraws>(),
                [configured.Stage],
                _clock);

            var materialized = MaterializeMatches.Execute(
                competition,
                configured.Stage,
                new StageDraws(configured.Stage.Id),
                [],
                _clock,
                [configured.Stage]);

            materialized.CreatedMatches.Should().HaveCount(ChampionshipTeamCount * (ChampionshipTeamCount - 1) / 2);
            foreach (var match in materialized.CreatedMatches)
            {
                matches.Add(match);
            }

            await unitOfWork.SaveChangesAsync();
        }

        using (var scope = fixture.CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var db = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();

            var loaded = await stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Structure);
            loaded.Should().NotBeNull();

            var expectedMatchdayIds = await db.Set<Matchday>()
                .AsNoTracking()
                .Where(matchday => EF.Property<StageId>(matchday, "stage_id") == stageId)
                .OrderBy(matchday => EF.Property<int>(matchday, "SortOrder"))
                .Select(matchday => matchday.Id)
                .ToListAsync();

            expectedMatchdayIds.Should().HaveCount(ChampionshipTeamCount - 1);
            loaded.Matchdays.Select(matchday => matchday.Id).Should().Equal(expectedMatchdayIds);

            foreach (var matchdayId in expectedMatchdayIds)
            {
                var expectedFixtureIds = await db.Set<Fixture>()
                    .AsNoTracking()
                    .Where(instance => EF.Property<MatchdayId>(instance, "matchday_id") == matchdayId)
                    .OrderBy(instance => EF.Property<int>(instance, "SortOrder"))
                    .Select(fixture1 => fixture1.Id)
                    .ToListAsync();

                var matchday = loaded.Matchdays.Single(candidate => candidate.Id.Equals(matchdayId));
                matchday.Fixtures.Select(fixture1 => fixture1.Id).Should().Equal(expectedFixtureIds);
            }

            var forUpdate = await stages.GetByIdForUpdateAsync(stageId);
            forUpdate.Should().NotBeNull();
            forUpdate.Matchdays.Select(matchday => matchday.Id).Should().Equal(expectedMatchdayIds);
        }
    }
}
