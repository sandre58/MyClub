// -----------------------------------------------------------------------
// <copyright file="SeedSnapshotCache.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Templates;
using MyClub.PlayUp.Development.Tests.Diagnostics;

namespace MyClub.PlayUp.Development.Tests.Support;

/// <summary>
/// Seeds a Postgres fixture once per spec list. The first run seeds through the product use cases, then copies the
/// database (<c>CREATE DATABASE ... TEMPLATE</c>) and the media files; later runs restore that copy. Each test still
/// starts from a database of its own, only without replaying hundreds of use cases.
/// </summary>
/// <remarks>
/// A restored seed is the same as its first run, stage and match ids included: a test that compares two seed runs
/// (determinism) must call the runners itself.
/// </remarks>
internal sealed class SeedSnapshotCache(
    Func<IServiceProvider> services,
    string adminConnectionString,
    string databaseName,
    string mediaStorageRoot)
{
    private readonly Dictionary<string, string> _snapshots = new(StringComparer.Ordinal);

    private string SnapshotMediaRoot => mediaStorageRoot + "-snapshots";

    public Task ResetAndRunAsync(IEnumerable<SeedSpec> specs) =>
        SeedAsync("scenario", specs, items => services().GetRequiredService<ScenarioRunner>().ResetAndRunAsync(items));

    public Task ResetAndRunTemplatesAsync(IEnumerable<SeedSpec> specs) =>
        SeedAsync("template", specs, items => services().GetRequiredService<TemplateRunner>().ResetAndRunAsync(items));

    public void DeleteSnapshotMedia()
    {
        if (Directory.Exists(SnapshotMediaRoot))
        {
            Directory.Delete(SnapshotMediaRoot, recursive: true);
        }
    }

    private static void CopyDirectory(string source, string target)
    {
        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }

        Directory.CreateDirectory(target);

        // A seed that stored no media may leave no media folder: the copy is then empty.
        if (!Directory.Exists(source))
        {
            return;
        }

        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)));
        }
    }

    private async Task SeedAsync(string kind, IEnumerable<SeedSpec> specs, Func<SeedSpec[], Task> seed)
    {
        var items = specs.ToArray();

        // "ligue-1" and "ligue-1:running" are the same seed: key on what the runner executes.
        var key = kind + ":" + string.Join('|', items.Select(item => $"{item.Id}:{item.EffectiveProgress}"));
        if (_snapshots.TryGetValue(key, out var snapshot))
        {
            await CloneDatabaseAsync(snapshot, databaseName).ConfigureAwait(false);
            CopyDirectory(Path.Combine(SnapshotMediaRoot, snapshot), mediaStorageRoot);
            return;
        }

        var profiler = services().GetRequiredService<SeedSqlProfiler>();
        profiler.Start();
        var watch = Stopwatch.StartNew();
        await seed(items).ConfigureAwait(false);
        var profile = profiler.Stop(key, watch.Elapsed);
        await File.AppendAllTextAsync(Path.Combine(AppContext.BaseDirectory, $"seed-profile-{databaseName}.txt"), profile).ConfigureAwait(false);
        snapshot = databaseName + "_seed_" + _snapshots.Count.ToString(CultureInfo.InvariantCulture);
        await CloneDatabaseAsync(databaseName, snapshot).ConfigureAwait(false);
        CopyDirectory(mediaStorageRoot, Path.Combine(SnapshotMediaRoot, snapshot));
        _snapshots[key] = snapshot;
    }

    private async Task CloneDatabaseAsync(string source, string target)
    {
        // CREATE DATABASE ... TEMPLATE refuses a source with open sessions, idle pooled ones included.
        Npgsql.NpgsqlConnection.ClearAllPools();
        var admin = new Npgsql.NpgsqlConnection(adminConnectionString);
        await using (admin.ConfigureAwait(false))
        {
            await admin.OpenAsync().ConfigureAwait(false);
#pragma warning disable CA2100 // Database names are fixture constants, not user input.
            string[] statements =
            [
                $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{source}' AND pid <> pg_backend_pid();",
                $"DROP DATABASE IF EXISTS \"{target}\" WITH (FORCE);",
                $"CREATE DATABASE \"{target}\" TEMPLATE \"{source}\";",
            ];
            foreach (var sql in statements)
            {
                var command = new Npgsql.NpgsqlCommand(sql, admin);
                await using (command.ConfigureAwait(false))
                {
                    await command.ExecuteNonQueryAsync().ConfigureAwait(false);
                }
            }
#pragma warning restore CA2100
        }
    }
}
