// -----------------------------------------------------------------------
// <copyright file="CompetitionListRow.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// Slim read projection for the Competition List (no entries or rosters).
/// </summary>
/// <param name="Id">Competition identity.</param>
/// <param name="Name">Competition name.</param>
/// <param name="Status">Lifecycle status.</param>
/// <param name="ShortName">Short name when set.</param>
/// <param name="LogoMediaId">Logo media when set.</param>
/// <param name="ScheduledStart">Declared start when set.</param>
/// <param name="ScheduledEnd">Declared end when set.</param>
public sealed record CompetitionListRow(
    CompetitionId Id,
    CompetitionName Name,
    CompetitionStatus Status,
    ShortName? ShortName,
    LogoMediaId? LogoMediaId,
    DateTimeOffset? ScheduledStart,
    DateTimeOffset? ScheduledEnd);
