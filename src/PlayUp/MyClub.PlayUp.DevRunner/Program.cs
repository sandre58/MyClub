// -----------------------------------------------------------------------
// <copyright file="Program.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Templates;
using MyClub.PlayUp.DevRunner;
using MyClub.PlayUp.DevRunner.Setup;
using MyClub.PlayUp.Infrastructure.DependencyInjection;

// Usage:
//   --setup [--no-docker] [--no-run]
//   --reset --templates ligue-1:prepared --scenarios groups:running
//   --scenarios random:finished --seed 7
//   --list / --list-templates
try
{
    await RunAsync(args).ConfigureAwait(false);
}
catch (InvalidOperationException exception)
{
#pragma warning disable CA1849
    Console.Error.WriteLine(exception.Message);
#pragma warning restore CA1849
    Environment.ExitCode = 1;
}

static async Task RunAsync(string[] args)
{
    var options = CliOptions.Parse(args);
    if (options.ShowHelp)
    {
        CliOptions.PrintHelp();
        return;
    }

    var configuration = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", true)
        .AddUserSecrets(typeof(Program).Assembly, true)
        .AddEnvironmentVariables()
        .Build();

    string? repositoryRoot = null;
    SetupConnections? setup = null;
    if (options.Setup)
    {
        repositoryRoot = SetupCommand.FindRepositoryRoot(AppContext.BaseDirectory);
        setup = await SetupCommand.PrepareAsync(configuration, repositoryRoot, !options.NoDocker).ConfigureAwait(false);
    }

    var connectionString = setup?.PlayUp ?? configuration.GetConnectionString(DevDatabaseGuard.ConnectionStringName);
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            $"Connection string '{DevDatabaseGuard.ConnectionStringName}' is not configured. "
            + "Set User Secrets / env ConnectionStrings__PlayUpDev "
            + $"(database name must end with '{DevDatabaseGuard.RequiredDatabaseNameSuffix}').");
    }

    DevDatabaseGuard.ValidateForDestructiveUse(connectionString);

    var mediaConnectionString = setup?.Media ?? configuration.GetConnectionString("Media") ?? connectionString;
    DevDatabaseGuard.ValidateForDestructiveUse(mediaConnectionString, "Media");

    var mediaStorageRoot = DevRunnerMediaStorageRoot.Resolve(configuration);

    var wantsRandom = options.Scenarios.Any(static s =>
        string.Equals(s.Id, "random", StringComparison.OrdinalIgnoreCase));
    var seed = options.Seed
               ?? (wantsRandom
                   ? Environment.TickCount
                   : configuration.GetValue("PlayUp:Development:Seed", 42));
    if (options.Seed is null && wantsRandom)
    {
#pragma warning disable CA1303
        Console.WriteLine($"Using clock-derived seed={seed} for random scenario.");
#pragma warning restore CA1303
    }

    var workspace = new DevelopmentWorkspaceOptions { Seed = seed };

    var services = new ServiceCollection();
    services.AddPlayUpInfrastructure(connectionString);
    services.AddDevRunnerPlayUpDatabaseReset();
    services.AddMediaInfrastructure(mediaConnectionString, mediaStorageRoot);
    services.AddSingleton<IWorkspaceStore>(sp => new PostgresWorkspaceStore(
        sp.GetRequiredService<IServiceScopeFactory>(),
        mediaStorageRoot));
    services.AddPlayUpDevelopmentWorkspace(workspace);
    await using var provider = services.BuildServiceProvider();

    var scenarioCatalog = provider.GetRequiredService<ScenarioCatalog>();
    var templateCatalog = provider.GetRequiredService<TemplateCatalog>();

    if (options.List)
    {
        foreach (var scenario in scenarioCatalog.All.OrderBy(static s => s.Id, StringComparer.Ordinal))
        {
            var progressNote = scenario.AcceptsProgress ? "progress=prepared|running|finished" : "no-progress";
            Console.WriteLine($"{scenario.Id}\t{scenario.Category}\t{progressNote}\t{scenario.Description}");
        }

        return;
    }

    if (options.ListTemplates)
    {
        foreach (var template in templateCatalog.All.OrderBy(static t => t.Id, StringComparer.Ordinal))
        {
            Console.WriteLine($"{template.Id}\tprogress=prepared|running|finished\t{template.Description}");
        }

        return;
    }

    async Task ResetWorkspaceAsync()
    {
        WorkspaceResetReporter.Print(connectionString, mediaConnectionString, mediaStorageRoot);
        await provider.GetRequiredService<IWorkspaceStore>().ResetAsync().ConfigureAwait(false);
    }

    if (setup is not null)
    {
        if (options.Reset)
        {
            await ResetWorkspaceAsync().ConfigureAwait(false);
        }

        bool isEmpty;
        using (var emptinessScope = provider.CreateScope())
        {
            var repository = emptinessScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            isEmpty = (await repository.ListAsync().ConfigureAwait(false)).Count == 0;
        }

        if (isEmpty)
        {
            Console.WriteLine("Seeding sample data (ligue-1)...");
            await provider.GetRequiredService<TemplateRunner>()
                .RunAsync([SeedSpec.Parse("ligue-1")], options.Reset)
                .ConfigureAwait(false);
        }

        Console.WriteLine("Workstation ready.");
        if (!options.NoRun)
        {
            Environment.ExitCode = await SetupCommand.RunHostAsync(repositoryRoot!).ConfigureAwait(false);
        }

        return;
    }

    var hasWork = options.Templates.Count > 0 || options.Scenarios.Count > 0;
    if (options.Reset && !hasWork)
    {
        await ResetWorkspaceAsync().ConfigureAwait(false);
#pragma warning disable CA1303
        Console.WriteLine("Workspace reset (no templates/scenarios).");
#pragma warning restore CA1303
        return;
    }

    if (!hasWork)
    {
        CliOptions.PrintHelp();
        throw new InvalidOperationException(
            "Specify --templates, --scenarios, --reset, --list, and/or --list-templates.");
    }

    var templateRunner = provider.GetRequiredService<TemplateRunner>();
    var scenarioRunner = provider.GetRequiredService<ScenarioRunner>();

    // Check every requested seed before the reset: an unknown id must not cost the existing data.
    templateRunner.EnsureCanRun(options.Templates);
    scenarioRunner.EnsureCanRun(options.Scenarios);

    if (!options.Reset)
    {
        await templateRunner.EnsureAbsentAsync(options.Templates).ConfigureAwait(false);
        await scenarioRunner.EnsureAbsentAsync(options.Scenarios).ConfigureAwait(false);
    }

    if (options.Reset)
    {
        await ResetWorkspaceAsync().ConfigureAwait(false);
    }

    if (options.Templates.Count > 0)
    {
        // Wipe on failure only after --reset: never destroy a workspace the user seeded earlier.
        await templateRunner.RunAsync(options.Templates, options.Reset).ConfigureAwait(false);
    }

    if (options.Scenarios.Count > 0)
    {
        // Wipe on failure only after --reset: never destroy a workspace the user seeded earlier.
        await scenarioRunner.RunAsync(options.Scenarios, options.Reset).ConfigureAwait(false);
    }

    using var scope = provider.CreateScope();
    var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
    foreach (var competition in await competitions.ListAsync().ConfigureAwait(false))
    {
        Console.WriteLine($"competitionId={competition.Id.Value}");
    }
}
