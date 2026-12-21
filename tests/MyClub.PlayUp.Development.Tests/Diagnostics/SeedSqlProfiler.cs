// -----------------------------------------------------------------------
// <copyright file="SeedSqlProfiler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MyClub.PlayUp.Development.Tests.Diagnostics;

/// <summary>
/// Where a seed spends its time, grouped by SQL statement shape: executing the statement, reading its rows (EF
/// materialization included) and the application time before it (since the previous statement ended: loading code,
/// domain work, change detection). <c>SeedSnapshotCache</c> writes it next to the test assembly; the CI "Report test
/// durations" step prints it.
/// </summary>
/// <remarks>Seeds of one fixture run one at a time, so one clock for "previous statement ended" is enough.</remarks>
internal sealed partial class SeedSqlProfiler : DbCommandInterceptor
{
    private readonly ConditionalWeakTable<DbCommand, Running> _running = [];
    private readonly Dictionary<string, ShapeStats> _shapes = new(StringComparer.Ordinal);
    private long _lastEnd;
    private bool _recording;

    public void Start()
    {
        lock (_shapes)
        {
            _shapes.Clear();
            _recording = true;
            _lastEnd = Stopwatch.GetTimestamp();
        }
    }

    public string Stop(string seed, TimeSpan elapsed)
    {
        lock (_shapes)
        {
            _recording = false;
            var stats = _shapes.Values;
            var report = new StringBuilder();
            var commands = stats.Sum(shape => shape.Count);
            var rows = stats.Sum(shape => shape.Rows);
            var execute = Seconds(total(shape => shape.Execute));
            var read = Seconds(total(shape => shape.Read));
            var before = Seconds(total(shape => shape.Before));
            report.AppendLine(CultureInfo.InvariantCulture,
                $"{seed}: {elapsed.TotalSeconds:F1} s, {commands} SQL commands, executing {execute} s, reading {rows} rows {read} s, application before statements {before} s");
            Append(
                report,
                "  costliest reads (execute + read):",
                _shapes.OrderByDescending(pair => pair.Value.Execute + pair.Value.Read));
            Append(report, "  most application time before:", _shapes.OrderByDescending(pair => pair.Value.Before));
            return report.ToString();

            TimeSpan total(Func<ShapeStats, TimeSpan> part) =>
                stats.Aggregate(TimeSpan.Zero, (span, shape) => span + part(shape));
        }
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Begin(command);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Begin(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override DbDataReader ReaderExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result)
    {
        Executed(command, false);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        Executed(command, false);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult DataReaderDisposing(
        DbCommand command,
        DataReaderDisposingEventData eventData,
        InterceptionResult result)
    {
        lock (_shapes)
        {
            if (!_recording || !_running.TryGetValue(command, out var running) || running.Executed is not { } executed)
                return base.DataReaderDisposing(command, eventData, result);
            var now = Stopwatch.GetTimestamp();
            running.Stats.Read += Stopwatch.GetElapsedTime(executed, now);
            running.Stats.Rows += eventData.ReadCount;
            _running.Remove(command);
            _lastEnd = now;
        }

        return base.DataReaderDisposing(command, eventData, result);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        Begin(command);
        return base.NonQueryExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Begin(command);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Executed(command, true);
        return base.NonQueryExecuted(command, eventData, result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        Executed(command, true);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result)
    {
        Begin(command);
        return base.ScalarExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        Begin(command);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        Executed(command, true);
        return base.ScalarExecuted(command, eventData, result);
    }

    public override ValueTask<object?> ScalarExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result,
        CancellationToken cancellationToken = default)
    {
        Executed(command, true);
        return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    private static string Seconds(TimeSpan value) => value.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture);

    private static void Append(StringBuilder report, string title, IEnumerable<KeyValuePair<string, ShapeStats>> shapes)
    {
        report.AppendLine(title);
        foreach (var (shape, stats) in shapes.Take(6))
        {
            report.AppendLine(
                CultureInfo.InvariantCulture,
                $"    {stats.Count,6} x  exec {Seconds(stats.Execute),5}  read {Seconds(stats.Read),5} ({stats.Rows} rows)  before {Seconds(stats.Before),5}  {shape}");
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private void Begin(DbCommand command)
    {
        lock (_shapes)
        {
            if (!_recording)
            {
                return;
            }

            var text = Whitespace().Replace(command.CommandText, " ").Trim();
            var shape = text.Length > 120 ? text[..120] : text;
            if (!_shapes.TryGetValue(shape, out var stats))
            {
                stats = new ShapeStats();
                _shapes[shape] = stats;
            }

            var now = Stopwatch.GetTimestamp();
            stats.Count++;
            stats.Before += Stopwatch.GetElapsedTime(_lastEnd, now);
            _running.AddOrUpdate(command, new Running(stats, now));
        }
    }

    private void Executed(DbCommand command, bool endsStatement)
    {
        lock (_shapes)
        {
            if (!_recording || !_running.TryGetValue(command, out var running))
            {
                return;
            }

            var now = Stopwatch.GetTimestamp();
            running.Stats.Execute += Stopwatch.GetElapsedTime(running.Started, now);
            if (endsStatement)
            {
                _running.Remove(command);
                _lastEnd = now;
            }
            else
            {
                running.Executed = now;
            }
        }
    }

    private sealed class ShapeStats
    {
        public int Count { get; set; }

        public int Rows { get; set; }

        public TimeSpan Execute { get; set; }

        public TimeSpan Read { get; set; }

        public TimeSpan Before { get; set; }
    }

    private sealed class Running(ShapeStats stats, long started)
    {
        public ShapeStats Stats { get; } = stats;

        public long Started { get; } = started;

        public long? Executed { get; set; }
    }
}
