// -----------------------------------------------------------------------
// <copyright file="Standing.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Standings;

/// <summary>
/// Calculated standing view (never an entity; not persisted).
/// </summary>
public sealed class Standing
{
    private readonly StandingRow[] _rows;

    /// <summary>
    /// Initializes a new instance of the <see cref="Standing"/> class.
    /// </summary>
    /// <param name="rows">Ordered rows (position ascending).</param>
    public Standing(IReadOnlyList<StandingRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _rows = [.. rows];
    }

    /// <summary>
    /// Gets the ordered standing rows.
    /// </summary>
    public IReadOnlyList<StandingRow> Rows => _rows;

    /// <summary>
    /// Returns the ranking without <paramref name="excluded"/>, positions renumbered from 1 in the same order.
    /// Row statistics are unchanged, so matches against excluded entries still count.
    /// </summary>
    /// <param name="excluded">Entries to leave out.</param>
    /// <returns>This standing when none of them is ranked; otherwise a new one.</returns>
    public Standing Without(IReadOnlySet<EntryId> excluded)
    {
        ArgumentNullException.ThrowIfNull(excluded);
        if (!_rows.Any(row => excluded.Contains(row.EntryId)))
        {
            return this;
        }

        return new Standing(
        [
            .. _rows
                .Where(row => !excluded.Contains(row.EntryId))
                .Select((row, index) => new StandingRow(
                    row.EntryId,
                    index + 1,
                    row.Played,
                    row.Wins,
                    row.Draws,
                    row.Losses,
                    row.GoalsFor,
                    row.GoalsAgainst,
                    row.Points))
        ]);
    }

    /// <summary>
    /// Finds the row for an entry, if present.
    /// </summary>
    /// <param name="entryId">Entry identity.</param>
    /// <returns>The row, or <see langword="null" />.</returns>
    public StandingRow? Find(EntryId entryId) =>
        _rows.FirstOrDefault(r => r.EntryId.Equals(entryId));

    /// <summary>
    /// Gets the entry at a 1-based position, if present.
    /// </summary>
    /// <param name="position">1-based position.</param>
    /// <returns>The entry identity, or <see langword="null" />.</returns>
    public EntryId? EntryAt(int position) =>
        _rows.FirstOrDefault(r => r.Position == position)?.EntryId;
}
