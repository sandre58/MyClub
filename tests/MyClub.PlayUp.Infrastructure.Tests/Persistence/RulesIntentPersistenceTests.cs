// -----------------------------------------------------------------------
// <copyright file="RulesIntentPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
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

/// <summary>
/// An edit that changes intents but expands to the same paths must still be saved.
/// </summary>
[Trait("Category", "Integration")]
public sealed class RulesIntentPersistenceTests : IAsyncLifetime
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.Zero));

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .Build();

    public async Task InitializeAsync() => await _container.StartAsync().ConfigureAwait(false);

    public async Task DisposeAsync() => await _container.DisposeAsync().ConfigureAwait(false);

    [IntegrationFact]
    public async Task Qualification_intent_only_edit_is_persisted_after_reloadAsync()
    {
        var destinationStageId = StageId.New();
        var initial = QualificationRules.FromIntents(
            [new QualificationIntent(IntentId.New(), 1, QualificationIntentSourceKind.Overall, 1, 2, destinationStageId)],
            []);
        var replacement = QualificationRules.FromIntents(
            [
                new QualificationIntent(IntentId.New(), 1, QualificationIntentSourceKind.Overall, 1, 1, destinationStageId),
                new QualificationIntent(IntentId.New(), 2, QualificationIntentSourceKind.Overall, 2, 2, destinationStageId)
            ],
            []);
        replacement.Paths.Should().Equal(initial.Paths);

        var stageId = await SeedStageAsync(stage => stage.ReplaceQualificationRules(initial, _clock))
            .ConfigureAwait(false);

        using (var scope = CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var loaded = await stages.GetByIdForUpdateAsync(stageId).ConfigureAwait(false);
            loaded!.ReplaceQualificationRules(replacement, _clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync().ConfigureAwait(false);
        }

        using var verifyScope = CreateScope();
        var reloaded = await verifyScope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId)
            .ConfigureAwait(false);
        reloaded!.Regulation.QualificationRules.Should().Be(replacement);
        reloaded.Regulation.QualificationRules!.Intents.Should().Equal(replacement.Intents);
    }

    [IntegrationFact]
    public async Task Progression_intent_only_edit_is_persisted_after_reloadAsync()
    {
        var destinationStageId = StageId.New();
        RoundId roundId = default;
        ProgressionRules? initial = null;

        var stageId = await SeedStageAsync(stage =>
        {
            roundId = stage.AddRound("QF", _clock).Id;
            stage.AddSlot("KO-A");
            stage.AddSlot("KO-B");
            stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
            initial = ProgressionRules.FromIntents(
                [new ProgressionIntent(IntentId.New(), 1, roundId, ProgressionOutcome.Winner, destinationStageId)],
                stage.Rounds,
                stage.BracketPairs);
            CompetitionStructureFixture.ReplaceProgressionRules(stage, initial, _clock, [stage]);
        }).ConfigureAwait(false);

        ProgressionRules replacement;
        using (var scope = CreateScope())
        {
            var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
            var loaded = await stages.GetByIdForUpdateAsync(stageId).ConfigureAwait(false);
            replacement = ProgressionRules.FromIntents(
                [new ProgressionIntent(IntentId.New(), 1, roundId, ProgressionOutcome.Winner, destinationStageId)],
                loaded!.Rounds,
                loaded.BracketPairs);
            replacement.Paths.Should().Equal(initial!.Paths);

            CompetitionStructureFixture.ReplaceProgressionRules(loaded, replacement, _clock, [loaded]);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync().ConfigureAwait(false);
        }

        using var verifyScope = CreateScope();
        var reloaded = await verifyScope.ServiceProvider.GetRequiredService<IStageRepository>()
            .GetByIdForUpdateAsync(stageId)
            .ConfigureAwait(false);
        reloaded!.Regulation.ProgressionRules.Should().Be(replacement);
        reloaded.Regulation.ProgressionRules!.Intents.Should().Equal(replacement.Intents);
    }

    private async Task<StageId> SeedStageAsync(Action<Stage> configure)
    {
        using var scope = CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PlayUpDbContext>();
        await context.Database.MigrateAsync().ConfigureAwait(false);

        var competition = Competition.Create(new CompetitionName("Intent edits"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(competition.Id, new StageName("Source"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        configure(stage);

        scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().Add(competition);
        scope.ServiceProvider.GetRequiredService<IStageRepository>().Add(stage);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync().ConfigureAwait(false);
        return stage.Id;
    }

    private IServiceScope CreateScope()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(_container.GetConnectionString());
        var provider = services.BuildServiceProvider(true);
        return provider.CreateScope();
    }
}
