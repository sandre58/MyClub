// -----------------------------------------------------------------------
// <copyright file="RebuildGroupReferencesPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Testcontainers.PostgreSql;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public sealed class RebuildGroupReferencesPersistenceTests : IAsyncLifetime
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Rebuild_persists_kept_groups_and_removes_rules_of_removed_groupsAsync()
    {
        StageId groupsId;
        GroupId[] before;
        using (var scope = CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
            await context.Database.MigrateAsync().ConfigureAwait(false);

            var competition = Competition.Create(new CompetitionName("Rebuild"), SampleRegulations.Standard(), _clock);
            var groups = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
            groups.AddGroup("A", 2, _clock);
            groups.AddGroup("B", 2, _clock);
            groups.AddGroup("C", 2, _clock);
            groups.AddMatchday(1, _clock);
            var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
            league.AddMatchday(1, _clock);
            before = [.. groups.Groups.Select(group => group.Id)];
            groups.ReplaceQualificationRules(
                QualificationRules.FromIntents(
                    [new QualificationIntent(IntentId.New(), 1, QualificationIntentSourceKind.EachGroup, 1, 1, league.Id)],
                    before),
                _clock);
            competition.AddStage(groups.Id, _clock);
            competition.AddStage(league.Id, _clock);
            groupsId = groups.Id;

            scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().Add(competition);
            scope.ServiceProvider.GetRequiredService<IStageRepository>().Add(groups);
            scope.ServiceProvider.GetRequiredService<IStageRepository>().Add(league);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync().ConfigureAwait(false);
        }

        using (var scope = CreateScope())
        {
            var (impact, _) = await CreateExecutor(scope)
                .RebuildStageStructureAsync(groupsId, (name, _) => StructureIntent.Groups([3, 3], name))
                .ConfigureAwait(false);
            impact.RemovedQualificationPaths.Should().Be(1);
        }

        using var verifyScope = CreateScope();
        var reloaded = await verifyScope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(groupsId)
            .ConfigureAwait(false);
        reloaded!.Groups.Select(group => group.Id).Should().Equal(before[0], before[1]);
        reloaded.Groups.Should().OnlyContain(group => group.Capacity == 3);
        reloaded.Regulation.QualificationRules!.Paths.Select(path => path.Source.GroupId)
            .Should().Equal(before[0], before[1]);
    }

    private IServiceScope CreateScope()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        var provider = services.BuildServiceProvider(true);
        return provider.CreateScope();
    }

    private UseCaseExecutor CreateExecutor(IServiceScope scope) =>
        new(
            scope.ServiceProvider.GetRequiredService<IStageRepository>(),
            scope.ServiceProvider.GetRequiredService<IStageScheduleRepository>(),
            scope.ServiceProvider.GetRequiredService<IStageDrawsRepository>(),
            scope.ServiceProvider.GetRequiredService<IStageStandingPenaltiesRepository>(),
            scope.ServiceProvider.GetRequiredService<IMatchRepository>(),
            scope.ServiceProvider.GetRequiredService<ICompetitionRepository>(),
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>(),
            _clock,
            new PermissiveMediaReferenceChecker(),
            VersionSevenIdentityGenerator.Instance,
            new SystemRandomSource(),
            NullLogger<UseCaseExecutor>.Instance);

    private sealed class PermissiveMediaReferenceChecker : IMediaReferenceChecker
    {
        [SuppressMessage("ReSharper", "UnusedParameter.Local", Justification = "Permissive test double.")]
        public Task<bool> ExistsAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
