// -----------------------------------------------------------------------
// <copyright file="StageEndpointResponseMapper.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Host.Contracts;

namespace MyClub.PlayUp.Host.Mapping;

/// <summary>
/// Maps stage resolution Application results to HTTP response contracts.
/// </summary>
internal static class StageEndpointResponseMapper
{
    internal static CascadeReplaceResponse ToCascadeReplaceResponse(CascadeReplaceResult result) =>
        new(
            result.VersionToken,
            [
                .. result.PlayedMatches
                    .Select(match => new CascadePlayedMatchDto(
                        match.MatchId,
                        match.StageId,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.HomeName,
                        match.AwayName,
                        match.StageName,
                        match.LegIndex))
            ],
            [
                .. result.Replacements
                    .Select(row => new CascadeReplacementDto(
                        row.StageId,
                        row.Target,
                        row.SlotKey,
                        row.GroupId,
                        row.PreviousEntryId,
                        row.EntryId))
            ]);

    internal static DefinitiveResolutionReleaseResponse ToDefinitiveResolutionReleaseResponse(
        DefinitiveResolutionReleaseResult result) =>
        new(
            result.VersionToken,
            [
                .. result.Releases
                    .Select(row => new DefinitiveResolutionReleaseRowDto(
                        row.StageId,
                        row.Target,
                        row.SlotKey,
                        row.GroupId,
                        row.EntryId,
                        row.EntryName,
                        row.StageName,
                        row.PlaceLabel,
                        row.PopulationRemoved,
                        row.SideEffect))
            ],
            [
                .. result.DetachedMatches
                    .Select(match => new ResolutionReleaseDetachedMatchDto(
                        match.MatchId,
                        match.StageId,
                        match.LegIndex,
                        match.Side,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.HomeName,
                        match.AwayName))
            ],
            [
                .. result.Exclusions
                    .Select(row => new DefinitiveResolutionReleaseExclusionDto(
                        row.StageId,
                        row.Target,
                        row.SlotKey,
                        row.GroupId,
                        row.EntryId,
                        row.EntryName,
                        row.StageName,
                        row.PlaceLabel,
                        row.Code))
            ],
            [
                .. result.AffectedOccupants
                    .Select(occupant => new ResolutionReleaseAffectedOccupantDto(
                        occupant.StageId,
                        occupant.Target,
                        occupant.SlotKey,
                        occupant.GroupId,
                        occupant.EntryId,
                        occupant.StateBefore,
                        occupant.StateAfter,
                        occupant.EntryName,
                        occupant.StageName,
                        occupant.PlaceLabel))
            ]);

    internal static ResolutionReleaseResponse ToResolutionReleaseResponse(ResolutionReleaseResult result) =>
        new(
            result.VersionToken,
            [
                .. result.Releases
                    .Select(row => new ResolutionReleaseRowDto(
                        row.StageId,
                        row.Target,
                        row.SlotKey,
                        row.GroupId,
                        row.EntryId,
                        row.EntryName))
            ],
            [
                .. result.DetachedMatches
                    .Select(match => new ResolutionReleaseDetachedMatchDto(
                        match.MatchId,
                        match.StageId,
                        match.LegIndex,
                        match.Side,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.HomeName,
                        match.AwayName))
            ],
            [
                .. result.AffectedOccupants
                    .Select(occupant => new ResolutionReleaseAffectedOccupantDto(
                        occupant.StageId,
                        occupant.Target,
                        occupant.SlotKey,
                        occupant.GroupId,
                        occupant.EntryId,
                        occupant.StateBefore,
                        occupant.StateAfter,
                        occupant.EntryName,
                        occupant.StageName,
                        occupant.PlaceLabel))
            ]);
}
