// -----------------------------------------------------------------------
// <copyright file="CompetitionListAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Assembles Competition List items from repository rows (no persisted read model).
/// </summary>
public static class CompetitionListAssembler
{
    /// <summary>
    /// Maps rows to list items (stable name then id order expected from caller).
    /// </summary>
    /// <param name="rows">Rows to project.</param>
    /// <returns>List item DTOs.</returns>
    public static IReadOnlyList<CompetitionListItemDto> Assemble(IReadOnlyList<CompetitionListRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        return
        [
            .. rows.Select(competition =>
                new CompetitionListItemDto(
                    competition.Id.Value,
                    competition.Name.Value,
                    competition.Status,
                    competition.ShortName?.Value,
                    competition.LogoMediaId?.Value,
                    competition.ScheduledStart,
                    competition.ScheduledEnd))
        ];
    }
}
