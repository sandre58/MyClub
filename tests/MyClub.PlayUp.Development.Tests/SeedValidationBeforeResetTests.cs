// -----------------------------------------------------------------------
// <copyright file="SeedValidationBeforeResetTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Templates;
using Xunit;

namespace MyClub.PlayUp.Development.Tests;

public sealed class SeedValidationBeforeResetTests
{
    [Theory]
    [InlineData("unknown-id")]
    [InlineData("groups,unknown-id")]
    public async Task Unknown_scenario_is_refused_before_the_reset(string specs)
    {
        var store = new SpyWorkspaceStore();
        await using var provider = BuildProvider(store);

        var act = () => provider.GetRequiredService<ScenarioRunner>().ResetAndRunAsync(Parse(specs));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*unknown-id*");
        store.ResetCount.Should().Be(0);
    }

    [Fact]
    public async Task Progress_on_a_scenario_without_progress_is_refused_before_the_reset()
    {
        var store = new SpyWorkspaceStore();
        await using var provider = BuildProvider(store);
        var scenario = provider.GetRequiredService<ScenarioCatalog>().All.First(static s => !s.AcceptsProgress);

        var act = () => provider.GetRequiredService<ScenarioRunner>()
            .ResetAndRunAsync(Parse($"{scenario.Id}:finished"));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*does not accept progress*");
        store.ResetCount.Should().Be(0);
    }

    [Fact]
    public async Task Unknown_template_is_refused_before_the_reset()
    {
        var store = new SpyWorkspaceStore();
        await using var provider = BuildProvider(store);

        var act = () => provider.GetRequiredService<TemplateRunner>().ResetAndRunAsync(Parse("ligue-1,unknown-id"));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*unknown-id*");
        store.ResetCount.Should().Be(0);
    }

    [Fact]
    public async Task Every_registered_id_is_accepted()
    {
        await using var provider = BuildProvider(new SpyWorkspaceStore());
        var scenarios = provider.GetRequiredService<ScenarioCatalog>().All.Select(static s => SeedSpec.Parse(s.Id));
        var templates = provider.GetRequiredService<TemplateCatalog>().All.Select(static t => SeedSpec.Parse(t.Id));

        var act = () =>
        {
            provider.GetRequiredService<ScenarioRunner>().EnsureCanRun(scenarios);
            provider.GetRequiredService<TemplateRunner>().EnsureCanRun(templates);
        };

        act.Should().NotThrow();
    }

    private static IEnumerable<SeedSpec> Parse(string specs) => specs.Split(',').Select(SeedSpec.Parse);

    private static ServiceProvider BuildProvider(IWorkspaceStore store)
    {
        var services = new ServiceCollection();
        services.AddSingleton(store);
        services.AddPlayUpDevelopmentWorkspace(new DevelopmentWorkspaceOptions { Seed = 42 });
        return services.BuildServiceProvider();
    }

    private sealed class SpyWorkspaceStore : IWorkspaceStore
    {
        public int ResetCount { get; private set; }

        public Task ResetAsync(CancellationToken cancellationToken = default)
        {
            ResetCount++;
            return Task.CompletedTask;
        }
    }
}
