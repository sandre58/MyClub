// -----------------------------------------------------------------------
// <copyright file="CascadeReplacePreviewRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Stages;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// Body of <c>POST /api/stages/{stageId}/resolution/cascade-preview</c>.
/// </summary>
/// <param name="Target">Occupant surface.</param>
/// <param name="EntryId">Stored entry.</param>
/// <param name="SlotKey">
/// Slot key when <paramref name="Target" /> is <see cref="StructureResolutionOccupantTarget.Slot"/>
/// .
/// </param>
/// <param name="GroupId">
/// Group id when <paramref name="Target" /> is
/// <see cref="StructureResolutionOccupantTarget.Group"/>.
/// </param>
public sealed record CascadeReplacePreviewRequest(
    [property: JsonRequired] StructureResolutionOccupantTarget Target,
    [property: JsonRequired] Guid EntryId,
    string? SlotKey,
    Guid? GroupId);

/// <summary>
/// Body of <c>POST /api/stages/{stageId}/resolution/cascade-replace</c>.
/// </summary>
/// <param name="Target">Occupant surface.</param>
/// <param name="EntryId">Stored entry.</param>
/// <param name="SlotKey">Slot key when <paramref name="Target" /> is a slot.</param>
/// <param name="GroupId">Group id when <paramref name="Target" /> is a group.</param>
/// <param name="VersionToken">Token returned by the preview.</param>
public sealed record CascadeReplaceConfirmRequest(
    [property: JsonRequired] StructureResolutionOccupantTarget Target,
    [property: JsonRequired] Guid EntryId,
    string? SlotKey,
    Guid? GroupId,
    [property: JsonRequired] string VersionToken);

/// <summary>
/// Preview or confirmation payload.
/// </summary>
/// <param name="VersionToken">State token. Send it back to confirm.</param>
/// <param name="PlayedMatches">Finished matches the cascade returns to not played.</param>
/// <param name="Replacements">Occupants whose entry changes. Empty on a preview that only warns.</param>
public sealed record CascadeReplaceResponse(
    string VersionToken,
    IReadOnlyList<CascadePlayedMatchDto> PlayedMatches,
    IReadOnlyList<CascadeReplacementDto> Replacements);

/// <summary>
/// One finished match listed in the cascade warning.
/// </summary>
/// <param name="MatchId">Match identity.</param>
/// <param name="StageId">Stage that owns the match.</param>
/// <param name="HomeEntryId">Home entry before the cascade.</param>
/// <param name="AwayEntryId">Away entry before the cascade.</param>
/// <param name="HomeName">Display name of <paramref name="HomeEntryId" />, or null when missing.</param>
/// <param name="AwayName">Display name of <paramref name="AwayEntryId" />, or null when missing.</param>
/// <param name="StageName">Name of the stage that owns the match, or null when missing.</param>
/// <param name="LegIndex">Leg of a multi-leg tie, or null for a single leg or an unknown attachment.</param>
public sealed record CascadePlayedMatchDto(
    Guid MatchId,
    Guid StageId,
    Guid? HomeEntryId,
    Guid? AwayEntryId,
    string? HomeName,
    string? AwayName,
    string? StageName,
    int? LegIndex);

/// <summary>
/// One occupant the cascade rewrote.
/// </summary>
public sealed record CascadeReplacementDto(
    Guid StageId,
    StructureResolutionOccupantTarget Target,
    string? SlotKey,
    Guid? GroupId,
    Guid PreviousEntryId,
    Guid EntryId);
