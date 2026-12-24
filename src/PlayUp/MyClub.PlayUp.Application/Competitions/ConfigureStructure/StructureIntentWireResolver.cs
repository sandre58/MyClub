// -----------------------------------------------------------------------
// <copyright file="StructureIntentWireResolver.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Maps structure HTTP wire fields to <see cref="StructureIntent"/> (format aliases, validation, defaults).
/// </summary>
public static class StructureIntentWireResolver
{
    /// <summary>
    /// Resolves a structure intent from configure / add / insert / rebuild wire fields.
    /// </summary>
    public static StructureIntent Resolve(
        string formatRaw,
        string? stageName,
        int? groupCount,
        int? participantsPerGroup,
        int[]? groupCapacities,
        int? bracketSize,
        int? firstRoundConfrontations,
        int? roundCount,
        bool? thirdPlace,
        string? matchGenerationFormatRaw,
        int? swissRoundCount,
        int? swissTeamCount,
        int? competitionMaximumTeams = null)
    {
        var format = formatRaw.Trim();
        var matchGenerationFormat = ParseMatchGenerationFormat(matchGenerationFormatRaw);
        var kind = ParseFormatKind(formatRaw, format);

        return kind switch
        {
            StructureFormatKind.Championship => StructureIntent.Championship(stageName, matchGenerationFormat),
            StructureFormatKind.Groups => ResolveGroupsIntent(
                stageName,
                groupCount,
                participantsPerGroup,
                groupCapacities,
                matchGenerationFormat),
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
                $"Unknown structure format '{formatRaw}'. Expected Championship, Groups, Cup, or Swiss.",
                ApplicationErrorCodes.InvalidStructureIntent)
        };
    }

    /// <summary>
    /// Parses Championship / Groups match generation format from the HTTP wire string.
    /// </summary>
    public static MatchGenerationFormat ParseMatchGenerationFormat(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return MatchGenerationFormat.SingleRoundRobin;
        }

        var token = value.Trim();
        if (Enum.TryParse<MatchGenerationFormat>(token, true, out var parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        throw new ApplicationFailureException(
            $"Unknown MatchGenerationFormat '{value}'. Expected SingleRoundRobin or DoubleRoundRobin.",
            ApplicationErrorCodes.InvalidStructureIntent);
    }

    private static StructureFormatKind ParseFormatKind(string formatRaw, string format)
    {
        if (IsChampionship(format))
        {
            return StructureFormatKind.Championship;
        }

        if (IsGroups(format))
        {
            return StructureFormatKind.Groups;
        }

        if (IsCup(format))
        {
            return StructureFormatKind.Cup;
        }

        if (IsSwiss(format))
        {
            return StructureFormatKind.Swiss;
        }

        throw new ApplicationFailureException(
            $"Unknown structure format '{formatRaw}'. Expected Championship, Groups, Cup, or Swiss.",
            ApplicationErrorCodes.InvalidStructureIntent);
    }

    private static bool IsChampionship(string format) =>
        format.Equals("Championship", StringComparison.OrdinalIgnoreCase)
        || format.Equals("Championnat", StringComparison.OrdinalIgnoreCase);

    private static bool IsGroups(string format) =>
        format.Equals("Groups", StringComparison.OrdinalIgnoreCase)
        || format.Equals("Groupes", StringComparison.OrdinalIgnoreCase);

    private static bool IsCup(string format) =>
        format.Equals("Cup", StringComparison.OrdinalIgnoreCase)
        || format.Equals("Coupe", StringComparison.OrdinalIgnoreCase);

    private static bool IsSwiss(string format) =>
        format.Equals("Swiss", StringComparison.OrdinalIgnoreCase);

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
