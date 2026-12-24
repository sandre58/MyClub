// -----------------------------------------------------------------------
// <copyright file="DatabaseResetCompositionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.DependencyInjection;

public sealed class DatabaseResetCompositionTests
{
    private const string ConnectionString = "Host=127.0.0.1;Database=myclub_unconnected;Username=x;Password=x";

    [Fact]
    public void AddPlayUpInfrastructure_does_not_register_database_reset()
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(ConnectionString);

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetService<IPlayUpDatabaseReset>().Should().BeNull();
    }

    [Fact]
    public void DevRunner_and_Host_composition_roots_opt_in_as_specified()
    {
        var repoRoot = LocateRepoRoot();
        var hostProgram = File.ReadAllText(Path.Combine(repoRoot, "src/PlayUp/MyClub.PlayUp.Host/Program.cs"));
        var devRunnerProgram = File.ReadAllText(Path.Combine(repoRoot, "src/PlayUp/MyClub.PlayUp.DevRunner/Program.cs"));

        hostProgram.Should().NotContain("AddDevRunnerPlayUpDatabaseReset");
        hostProgram.Should().NotContain("IPlayUpDatabaseReset");
        devRunnerProgram.Should().Contain("AddDevRunnerPlayUpDatabaseReset");
    }

    private static string LocateRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MyClub.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root was not found.");
    }
}
