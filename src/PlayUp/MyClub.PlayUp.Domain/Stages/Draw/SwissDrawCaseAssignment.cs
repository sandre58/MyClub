// -----------------------------------------------------------------------
// <copyright file="SwissDrawCaseAssignment.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// One Swiss draw case and its optional occupant (partial drafts allow null).
/// </summary>
public sealed record SwissDrawCaseAssignment
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SwissDrawCaseAssignment"/> class.
    /// </summary>
    /// <param name="caseKey">Case key (M1-H, …, BYE).</param>
    /// <param name="entryId">Occupant when assigned.</param>
    public SwissDrawCaseAssignment(string caseKey, EntryId? entryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseKey);
        Key = SwissDrawCaseKey.Parse(caseKey);
        EntryId = entryId;
    }

    /// <summary>
    /// Gets the parsed case key.
    /// </summary>
    public SwissDrawCaseKey Key { get; }

    /// <summary>
    /// Gets the case key string.
    /// </summary>
    public string CaseKey => Key.Value;

    /// <summary>
    /// Gets the occupant when assigned.
    /// </summary>
    public EntryId? EntryId { get; }
}
