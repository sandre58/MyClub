// -----------------------------------------------------------------------
// <copyright file="ResolutionReleasePreviewRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// Body of <c>POST /api/stages/{stageId}/resolution/release-preview</c>.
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
public sealed record ResolutionReleasePreviewRequest(
    [property: JsonRequired] StructureResolutionOccupantTarget Target,
    [property: JsonRequired] Guid EntryId,
    string? SlotKey,
    Guid? GroupId);

/// <summary>
/// Body of <c>POST /api/stages/{stageId}/resolution/release</c>.
/// </summary>
/// <param name="Target">Occupant surface.</param>
/// <param name="EntryId">Stored entry.</param>
/// <param name="SlotKey">Slot key when <paramref name="Target" /> is a slot.</param>
/// <param name="GroupId">Group id when <paramref name="Target" /> is a group.</param>
/// <param name="VersionToken">Token returned by the preview.</param>
public sealed record ResolutionReleaseConfirmRequest(
    [property: JsonRequired] StructureResolutionOccupantTarget Target,
    [property: JsonRequired] Guid EntryId,
    string? SlotKey,
    Guid? GroupId,
    [property: JsonRequired] string VersionToken);

/// <summary>
/// Preview or confirmation payload.
/// </summary>
/// <param name="VersionToken">State token. Send it back to confirm.</param>
/// <param name="Releases">Places cleared, including the population row when the team leaves the composition.</param>
/// <param name="DetachedMatches">Unplayed matches whose side becomes to be determined.</param>
/// <param name="AffectedOccupants">Other places whose freshness changes.</param>
public sealed record ResolutionReleaseResponse(
    string VersionToken,
    IReadOnlyList<ResolutionReleaseRowDto> Releases,
    IReadOnlyList<ResolutionReleaseDetachedMatchDto> DetachedMatches,
    IReadOnlyList<ResolutionReleaseAffectedOccupantDto> AffectedOccupants);

/// <summary>
/// One place cleared by the release.
/// </summary>
public sealed record ResolutionReleaseRowDto(
    Guid StageId,
    StructureResolutionOccupantTarget Target,
    string? SlotKey,
    Guid? GroupId,
    Guid EntryId,
    string? EntryName);

/// <summary>
/// One unplayed match whose side is cleared.
/// </summary>
public sealed record ResolutionReleaseDetachedMatchDto(
    Guid MatchId,
    Guid StageId,
    int LegIndex,
    Side Side,
    Guid? HomeEntryId,
    Guid? AwayEntryId,
    string? HomeName,
    string? AwayName);

/// <summary>
/// Another place whose freshness changes when this place is released.
/// </summary>
public sealed record ResolutionReleaseAffectedOccupantDto(
    Guid StageId,
    StructureResolutionOccupantTarget Target,
    string? SlotKey,
    Guid? GroupId,
    Guid EntryId,
    StructureResolutionFreshness StateBefore,
    StructureResolutionFreshness StateAfter,
    string? EntryName,
    string? StageName,
    string? PlaceLabel);
