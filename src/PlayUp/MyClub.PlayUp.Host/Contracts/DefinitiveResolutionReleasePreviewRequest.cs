// -----------------------------------------------------------------------
// <copyright file="DefinitiveResolutionReleasePreviewRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Stages;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// Body of <c>POST /api/stages/{sourceId}/resolution/release-definitive-preview</c>.
/// </summary>
/// <param name="DestinationStageId">When set, only places stored on this phase are considered.</param>
public sealed record DefinitiveResolutionReleasePreviewRequest(Guid? DestinationStageId);

/// <summary>
/// Body of <c>POST /api/stages/{sourceId}/resolution/release-definitive</c>.
/// </summary>
/// <param name="DestinationStageId">Destination filter used by the preview. Null considers every destination.</param>
/// <param name="VersionToken">Token returned by the preview.</param>
/// <param name="Places">Primary places from the preview, in that order. Population side effects are omitted.</param>
public sealed record DefinitiveResolutionReleaseConfirmRequest(
    Guid? DestinationStageId,
    string? VersionToken,
    IReadOnlyList<DefinitiveResolutionReleasePlaceRequest>? Places);

/// <summary>
/// Body of <c>POST /api/stages/{destinationId}/resolution/release-definitive-deleted</c>.
/// </summary>
/// <param name="VersionToken">Token returned by the deleted-source preview.</param>
/// <param name="Places">Primary places from that preview, in that order.</param>
public sealed record DeletedSourceDefinitiveReleaseConfirmRequest(
    string? VersionToken,
    IReadOnlyList<DefinitiveResolutionReleasePlaceRequest>? Places);

/// <summary>
/// One primary place to confirm.
/// </summary>
public sealed record DefinitiveResolutionReleasePlaceRequest(
    [property: JsonRequired] Guid StageId,
    [property: JsonRequired] StructureResolutionOccupantTarget Target,
    [property: JsonRequired] Guid EntryId,
    string? SlotKey,
    Guid? GroupId);

/// <summary>
/// Grouped preview or confirmation payload.
/// </summary>
public sealed record DefinitiveResolutionReleaseResponse(
    string VersionToken,
    IReadOnlyList<DefinitiveResolutionReleaseRowDto> Releases,
    IReadOnlyList<ResolutionReleaseDetachedMatchDto> DetachedMatches,
    IReadOnlyList<DefinitiveResolutionReleaseExclusionDto> Exclusions,
    IReadOnlyList<ResolutionReleaseAffectedOccupantDto> AffectedOccupants);

/// <summary>
/// One place cleared by the grouped release, or the population row removed with it.
/// </summary>
public sealed record DefinitiveResolutionReleaseRowDto(
    Guid StageId,
    StructureResolutionOccupantTarget Target,
    string? SlotKey,
    Guid? GroupId,
    Guid EntryId,
    string? EntryName,
    string? StageName,
    string? PlaceLabel,
    bool PopulationRemoved,
    bool SideEffect);

/// <summary>
/// A definitive place left in place, with the refusal or exception code.
/// </summary>
public sealed record DefinitiveResolutionReleaseExclusionDto(
    Guid StageId,
    StructureResolutionOccupantTarget Target,
    string? SlotKey,
    Guid? GroupId,
    Guid EntryId,
    string? EntryName,
    string? StageName,
    string? PlaceLabel,
    string Code);
