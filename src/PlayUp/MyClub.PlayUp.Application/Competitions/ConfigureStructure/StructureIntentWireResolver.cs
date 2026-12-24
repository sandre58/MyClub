// -----------------------------------------------------------------------
// <copyright file="StructureIntentWireResolver.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Maps typed structure request fields to <see cref="StructureIntent"/> (validation and defaults).
/// </summary>
public static class StructureIntentWireResolver
{
    /// <summary>
    /// Resolves a structure intent from configure / add / insert / rebuild fields.
    /// </summary>
    public static StructureIntent Resolve(
        StructureFormatKind format,
        string? stageName,
        int? groupCount,
        int? participantsPerGroup,
        int[]? groupCapacities,
        int? bracketSize,
        int? firstRoundConfrontations,
        int? roundCount,
        bool? thirdPlace,
        MatchGenerationFormat? matchGenerationFormat,
        int? swissRoundCount,
        int? swissTeamCount,
        int? competitionMaximumTeams = null)
    {
        var resolvedMatchGenerationFormat = matchGenerationFormat ?? MatchGenerationFormat.SingleRoundRobin;
        if (!Enum.IsDefined(resolvedMatchGenerationFormat))
        {
            throw new ApplicationFailureException(
                $"Unknown MatchGenerationFormat '{resolvedMatchGenerationFormat}'. Expected SingleRoundRobin or DoubleRoundRobin.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        return format switch
        {
            StructureFormatKind.Championship => StructureIntent.Championship(stageName, resolvedMatchGenerationFormat),
            StructureFormatKind.Groups => ResolveGroupsIntent(
                stageName,
                groupCount,
                participantsPerGroup,
                groupCapacities,
                resolvedMatchGenerationFormat),
            StructureFormatKind.Cup => StructureIntentCupResolver.Resolve(
                stageName,
                bracketSize,
                firstRoundConfrontations,
                roundCount,
                thirdPlace,
                competitionMaximumTeams),
            StructureFormatKind.Swiss => ResolveSwissIntent(
                stageName,
                swissRoundCount,
                swissTeamCount,
                competitionMaximumTeams),
            _ => throw new ApplicationFailureException(
                $"Unknown structure format '{format}'. Expected Championship, Groups, Cup, or Swiss.",
                ApplicationErrorCodes.InvalidStructureIntent)
        };
    }

    private static StructureIntent ResolveGroupsIntent(
        string? stageName,
        int? groupCount,
        int? participantsPerGroup,
        int[]? groupCapacities,
        MatchGenerationFormat matchGenerationFormat)
    {
        if (groupCapacities is { Length: > 0 })
        {
            if (groupCount is { } declaredCount && declaredCount != groupCapacities.Length)
            {
                throw new ApplicationFailureException(
                    "Groups format GroupCount must match GroupCapacities length.",
                    ApplicationErrorCodes.InvalidStructureIntent);
            }

            return StructureIntent.Groups(groupCapacities, stageName, matchGenerationFormat);
        }

        if (groupCount is null || participantsPerGroup is null)
        {
            throw new ApplicationFailureException(
                "Groups format requires GroupCount and ParticipantsPerGroup, or GroupCapacities.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        return StructureIntent.Groups(
            groupCount.Value,
            participantsPerGroup.Value,
            stageName,
            matchGenerationFormat);
    }

    private static StructureIntent ResolveSwissIntent(
        string? stageName,
        int? swissRoundCount,
        int? swissTeamCount,
        int? competitionMaximumTeams)
    {
        if (swissRoundCount is null)
        {
            throw new ApplicationFailureException(
                "Swiss format requires SwissRoundCount (≥ 1).",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        if (swissTeamCount is null)
        {
            throw new ApplicationFailureException(
                "Swiss format requires SwissTeamCount (2 ≤ N ≤ entry-rules maximum).",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        return StructureIntent.Swiss(
            swissRoundCount.Value,
            swissTeamCount.Value,
            stageName,
            competitionMaximumTeams);
    }
}
