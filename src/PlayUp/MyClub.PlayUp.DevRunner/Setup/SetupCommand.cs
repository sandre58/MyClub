// -----------------------------------------------------------------------
// <copyright file="SetupCommand.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Infrastructure.DependencyInjection;
using MyClub.Media.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Persistence;
using Npgsql;

namespace MyClub.PlayUp.DevRunner.Setup;

/// <summary>
/// Prepares a workstation: PostgreSQL, database, User Secrets and migrations.
/// </summary>
internal static class SetupCommand
{
    private const string HostProject = "src/PlayUp/MyClub.PlayUp.Host";

    private const string UserSecretsId = "MyClub.PlayUp.Host";

    /// <summary>
    /// Runs every step up to the migrated databases. Each step keeps what already exists.
    /// </summary>
    /// <param name="configuration">DevRunner configuration.</param>
    /// <param name="repositoryRoot">Repository root.</param>
    /// <param name="useDocker">Whether to start PostgreSQL with Docker Compose.</param>
    /// <returns>The connections the workstation now uses.</returns>
    public static async Task<SetupConnections> PrepareAsync(
        IConfiguration configuration,
        string repositoryRoot,
        bool useDocker)
    {
        var dotEnv = useDocker ? DotEnvFile.ReadOrCreate(Path.Combine(repositoryRoot, ".env")) : null;
        var connections = SetupConnections.Resolve(
            configuration.GetConnectionString("PlayUp"),
            configuration.GetConnectionString(DevDatabaseGuard.ConnectionStringName),
            configuration.GetConnectionString("Media"),
            () => dotEnv is null ? FromPassword() : FromDotEnv(dotEnv));

        if (useDocker)
        {
            Console.WriteLine("Starting PostgreSQL with Docker Compose...");
            await StartComposeAsync(repositoryRoot).ConfigureAwait(false);
        }

        await EnsureDatabaseAsync(connections.PlayUp).ConfigureAwait(false);
        await EnsureDatabaseAsync(connections.Media).ConfigureAwait(false);

        // Stored only once the server has accepted them.
        if (connections.MissingSecrets.Count > 0)
        {
            await StoreSecretsAsync(connections.MissingSecrets).ConfigureAwait(false);
            Console.WriteLine($"User Secrets written: {string.Join(", ", connections.MissingSecrets.Keys)}.");
        }

        Console.WriteLine("Applying migrations...");
        await MigrateAsync(connections).ConfigureAwait(false);
        return connections;
    }

    /// <summary>
    /// Runs the Host in the foreground until it stops.
    /// </summary>
    /// <param name="repositoryRoot">Repository root.</param>
    /// <returns>The exit code of the Host.</returns>
    public static async Task<int> RunHostAsync(string repositoryRoot)
    {
        Console.WriteLine("Starting the Host (Ctrl+C to stop). Readiness: GET /health/ready");

        // Ctrl+C reaches the Host too; wait for it to stop instead of exiting first.
        Console.CancelKeyPress += static (_, e) => e.Cancel = true;
        using var process = Start(new ProcessStartInfo("dotnet", ["run", "--project", HostProject])
        {
            WorkingDirectory = repositoryRoot
        });
        await process.WaitForExitAsync().ConfigureAwait(false);
        return process.ExitCode;
    }

    /// <summary>
    /// Finds the repository root above a folder.
    /// </summary>
    /// <param name="from">Folder to start from.</param>
    /// <returns>The folder holding the solution file.</returns>
    public static string FindRepositoryRoot(string from)
    {
        for (var directory = new DirectoryInfo(from); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MyClub.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Setup must run from a clone of the repository.");
    }

    private static string FromDotEnv(IReadOnlyDictionary<string, string> dotEnv) =>
        Build(Required(dotEnv, "POSTGRES_DB"), Required(dotEnv, "POSTGRES_USER"), Required(dotEnv, "POSTGRES_PASSWORD"));

    private static string Required(IReadOnlyDictionary<string, string> dotEnv, string name) =>
        dotEnv.TryGetValue(name, out var value) && value.Length > 0
            ? value
            : throw new InvalidOperationException($"'.env' has no value for {name} (see .env.example).");

    private static string FromPassword()
    {
        var password = Environment.GetEnvironmentVariable("PGPASSWORD");
        if (string.IsNullOrEmpty(password) && !Console.IsInputRedirected)
        {
            password = ReadMasked("Password of the PostgreSQL user 'myclub': ");
        }

        return string.IsNullOrEmpty(password)
            ? throw new InvalidOperationException("No password: set PGPASSWORD or run the setup in a terminal.")
            : Build("myclub_dev", "myclub", password);
    }

    private static string Build(string database, string userName, string password) =>
        new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = 5432,
            Database = database,
            Username = userName,
            Password = password
        }.ConnectionString;

    private static string ReadMasked(string prompt)
    {
        Console.Write(prompt);
        var password = new StringBuilder();
        for (var key = Console.ReadKey(true); key.Key != ConsoleKey.Enter; key = Console.ReadKey(true))
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                password.Length = Math.Max(0, password.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return password.ToString();
    }

    private static async Task StartComposeAsync(string repositoryRoot)
    {
        const string hint = "Start Docker, or use --no-docker with an existing PostgreSQL 18.";
        using var process = Start(
            new ProcessStartInfo("docker", ["compose", "up", "-d", "--wait"]) { WorkingDirectory = repositoryRoot },
            hint);
        await process.WaitForExitAsync().ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"'docker compose up' failed. {hint}");
        }
    }

    private static async Task EnsureDatabaseAsync(string connectionString)
    {
        if (await SetupDatabase.EnsureExistsAsync(connectionString).ConfigureAwait(false))
        {
            Console.WriteLine($"Database '{new NpgsqlConnectionStringBuilder(connectionString).Database}' created.");
        }
    }

    // Values go through standard input so that they never appear in a process list.
    private static async Task StoreSecretsAsync(IReadOnlyDictionary<string, string> secrets)
    {
        using var process = Start(new ProcessStartInfo("dotnet", ["user-secrets", "set", "--id", UserSecretsId])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        });
        await process.StandardInput.WriteAsync(JsonSerializer.Serialize(secrets)).ConfigureAwait(false);
        process.StandardInput.Close();
        _ = await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
        await process.WaitForExitAsync().ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("'dotnet user-secrets set' failed.");
        }
    }

    private static async Task MigrateAsync(SetupConnections connections)
    {
        var services = new ServiceCollection();
        services.AddPlayUpInfrastructure(connections.PlayUp);

        // Migrations do not touch the Media storage folder.
        services.AddMediaInfrastructure(connections.Media, Path.GetTempPath());

        var provider = services.BuildServiceProvider();
        await using (provider.ConfigureAwait(false))
        {
            var scope = provider.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                await scope.ServiceProvider.GetRequiredService<PlayUpDbContext>().Database.MigrateAsync()
                    .ConfigureAwait(false);
                await scope.ServiceProvider.GetRequiredService<MediaDbContext>().Database.MigrateAsync()
                    .ConfigureAwait(false);
            }
        }
    }

    private static Process Start(ProcessStartInfo startInfo, string? hint = null)
    {
        try
        {
            return Process.Start(startInfo)
                   ?? throw new InvalidOperationException($"'{startInfo.FileName}' did not start.");
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException($"'{startInfo.FileName}' was not found. {hint}", exception);
        }
    }
}
