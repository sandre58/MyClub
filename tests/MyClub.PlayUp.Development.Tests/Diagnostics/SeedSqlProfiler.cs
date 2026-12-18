// -----------------------------------------------------------------------
// <copyright file="SeedSqlProfiler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MyClub.PlayUp.Development.Tests.Diagnostics;

/// <summary>
/// Time spent executing SQL while a seed runs, grouped by statement shape. <c>SeedSnapshotCache</c> writes it
/// next to the test assembly; the CI "Report test durations" step prints it, to tell database time from
/// application time in the seeds that weigh on the test session budget.
/// </summary>
internal sealed partial class SeedSqlProfiler : DbCommandInterceptor
{
    private readonly Dictionary<string, (int Count, TimeSpan Duration)> _shapes = new(StringComparer.Ordinal);
    private bool _recording;

    public void Start()
    {
        lock (_shapes)
        {
            _shapes.Clear();
            _recording = true;
        }
    }

    public string Stop(string seed, TimeSpan elapsed)
    {
        lock (_shapes)
        {
            _recording = false;
            var count = _shapes.Values.Sum(shape => shape.Count);
            var sql = _shapes.Values.Aggregate(TimeSpan.Zero, (total, shape) => total + shape.Duration);
            var report = new StringBuilder();
            report.AppendLine(CultureInfo.InvariantCulture, $"{seed}: {elapsed.TotalSeconds:F1} s, {count} SQL commands, {sql.TotalSeconds:F1} s executing SQL");
            foreach (var (shape, value) in _shapes.OrderByDescending(pair => pair.Value.Duration).Take(6))
            {
                report.AppendLine(CultureInfo.InvariantCulture, $"    {value.Duration.TotalSeconds,6:F2} s {value.Count,6} x {shape}");
            }

            return report.ToString();
        }
    }

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        Record(command, eventData);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        Record(command, eventData);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Record(command, eventData);
        return base.NonQueryExecuted(command, eventData, result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        Record(command, eventData);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        Record(command, eventData);
        return base.ScalarExecuted(command, eventData, result);
    }

    public override ValueTask<object?> ScalarExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result,
        CancellationToken cancellationToken = default)
    {
        Record(command, eventData);
        return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private void Record(DbCommand command, CommandExecutedEventData eventData)
    {
        lock (_shapes)
        {
            if (!_recording)
            {
                return;
            }

            var text = Whitespace().Replace(command.CommandText, " ").Trim();
            var shape = text.Length > 140 ? text[..140] : text;
            var current = _shapes.GetValueOrDefault(shape);
            _shapes[shape] = (current.Count + 1, current.Duration + eventData.Duration);
        }
    }
}
