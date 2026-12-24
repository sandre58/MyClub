// -----------------------------------------------------------------------
// <copyright file="OrderedCollectionSaveDetectChangesPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

/// <summary>
/// Saving one tracked match must not run <see cref="ChangeTracker.DetectChanges" /> once per loaded fixture or group.
/// </summary>
[Collection("postgres")]
[Trait("Category", "Integration")]
public sealed class OrderedCollectionSaveDetectChangesPersistenceTests(PostgresFixture fixture)
{
    private const int MaxDetectChangesPerOrderedCollectionSave = 12;

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 24, 8, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Saving_one_match_does_not_scale_DetectChanges_with_fixture_countAsync()
    {
        var small = await MeasureDetectChangesOnSingleMatchSaveAsync(teamCount: 4);
        small.Count.Should().BeLessThanOrEqualTo(MaxDetectChangesPerOrderedCollectionSave);
        small.FixtureCount.Should().Be(6);

        var large = await MeasureDetectChangesOnSingleMatchSaveAsync(teamCount: 20);
        large.Count.Should().BeLessThanOrEqualTo(MaxDetectChangesPerOrderedCollectionSave);
        large.FixtureCount.Should().Be(190);

        large.Count.Should().Be(small.Count);
    }

    private async Task<(int Count, int FixtureCount)> MeasureDetectChangesOnSingleMatchSaveAsync(int teamCount)
    {
        var seeded = await SeedMaterializedChampionshipAsync(teamCount);
        var detectChangesCount = 0;

        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(fixture.ConnectionString, options =>
            options.LogTo(
                _ => Interlocked.Increment(ref detectChangesCount),
                (eventId, _) => eventId.Id == CoreEventId.DetectChangesStarting.Id));
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var match = await matches.GetByIdForUpdateAsync(seeded.MatchId);
        match.Should().NotBeNull();
        match.Start(_clock);

        detectChangesCount = 0;
        await unitOfWork.SaveChangesAsync();

        return (detectChangesCount, seeded.FixtureCount);
    }

    private async Task<(MatchId MatchId, int FixtureCount)> SeedMaterializedChampionshipAsync(int teamCount)
    {
        using var scope = fixture.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName($"League {teamCount}"), SampleRegulations.Standard(), _clock);
        for (var index = 0; index < teamCount; index++)
        {
            AddEntry.Execute(competition, $"E{index:D2}", _clock);
        }

        competitions.Add(competition);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], new Dictionary<StageId, StageDraws>());
        stages.Add(configured.Stage);
        await unitOfWork.SaveChangesAsync();

        var competitionStages = new List<Stage> { configured.Stage };
        StageLifecycleTestSupport.EnsureReadyForMaterialize(
            competition,
            configured.Stage,
            new Dictionary<StageId, StageDraws>(),
            competitionStages,
            _clock);

        var materialized = MaterializeMatches.Execute(
            competition,
            configured.Stage,
            new StageDraws(configured.Stage.Id),
            [],
            _clock,
            competitionStages);
        foreach (var match in materialized.CreatedMatches)
        {
            matches.Add(match);
        }

        var fixtureCount = configured.Stage.Matchdays.SelectMany(matchday => matchday.Fixtures).Count();
        materialized.CreatedMatches.Should().HaveCount(teamCount * (teamCount - 1) / 2);

        await unitOfWork.SaveChangesAsync();
        return (materialized.CreatedMatches[0].Id, fixtureCount);
    }
}
