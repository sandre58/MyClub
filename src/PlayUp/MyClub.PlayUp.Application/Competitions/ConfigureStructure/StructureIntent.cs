// -----------------------------------------------------------------------
// <copyright file="StructureIntent.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application command describing a typed structure configuration.
/// </summary>
/// <remarks>
/// Not a Domain concept. Factories validate format-specific parameters before Domain mutation.
/// Championship matchday seed is a construction constant in <see cref="StructureSkeleton"/> —
/// not part of this contract.
/// </remarks>
public sealed class StructureIntent
{
    private StructureIntent(
        StructureFormatKind format,
        string stageName,
        int groupCount,
        int participantsPerGroup,
        IReadOnlyList<int> groupCapacities,
        int bracketSize,
        MatchGenerationFormat matchGenerationFormat,
        int swissRoundCount,
        int? firstRoundConfrontations,
        int? cupRoundCount,
        bool thirdPlaceEnabled,
        int? swissTeamCount = null)
    {
        Format = format;
        StageName = stageName;
        GroupCount = groupCount;
        ParticipantsPerGroup = participantsPerGroup;
        GroupCapacities = groupCapacities;
        BracketSize = bracketSize;
        MatchGenerationFormat = matchGenerationFormat;
        SwissRoundCount = swissRoundCount;
        FirstRoundConfrontations = firstRoundConfrontations;
        CupRoundCount = cupRoundCount;
        ThirdPlaceEnabled = thirdPlaceEnabled;
        SwissTeamCount = swissTeamCount;
    }

    /// <summary>Gets the format kind.</summary>
    public StructureFormatKind Format { get; }

    /// <summary>Gets the primary stage display name.</summary>
    public string StageName { get; }

    /// <summary>Gets group count (Groups only).</summary>
    public int GroupCount { get; }

    /// <summary>
    /// Gets the uniform places-per-group shortcut (Groups only). Zero when capacities are heterogeneous.
    /// </summary>
    public int ParticipantsPerGroup { get; }

    /// <summary>
    /// Gets per-group declared capacities (Groups only). Empty for other formats.
    /// </summary>
    public IReadOnlyList<int> GroupCapacities { get; }

    /// <summary>Gets cup bracket size — power of two (Cup only).</summary>
    public int BracketSize { get; }

    /// <summary>Gets first-round confrontation count for cup tree birth (Cup tree only).</summary>
    public int? FirstRoundConfrontations { get; }

    /// <summary>Gets competitive round count for cup tree birth (Cup tree only).</summary>
    public int? CupRoundCount { get; }

    /// <summary>Gets a value indicating whether the cup tree includes a third-place match.</summary>
    public bool ThirdPlaceEnabled { get; }

    /// <summary>Gets a value indicating whether the cup intent materializes a multi-round tree.</summary>
    public bool IsCupTree => FirstRoundConfrontations is not null;

    /// <summary>
    /// Gets how Championship / Groups matches are generated (Cup / Swiss ignore this).
    /// </summary>
    public MatchGenerationFormat MatchGenerationFormat { get; }

    /// <summary>Gets planned Swiss round count K (Swiss only).</summary>
    public int SwissRoundCount { get; }

    /// <summary>Gets the Swiss team count N. Null when the intent is not Swiss.</summary>
    public int? SwissTeamCount { get; }

    /// <summary>
    /// Builds a championship intent (seed matchday is skeleton-internal; fixtures deferred).
    /// </summary>
    /// <param name="stageName">Optional stage name.</param>
    /// <param name="matchGenerationFormat">Single or double round-robin (default single).</param>
    /// <returns>Validated intent.</returns>
    public static StructureIntent Championship(
        string? stageName = null,
        MatchGenerationFormat matchGenerationFormat = MatchGenerationFormat.SingleRoundRobin) =>
        !Enum.IsDefined(matchGenerationFormat)
            ? throw new ApplicationFailureException(
                $"Unknown match generation format '{matchGenerationFormat}'.",
                ApplicationErrorCodes.InvalidStructureIntent)
            : new StructureIntent(
                StructureFormatKind.Championship,
                NormalizeStageName(stageName, "Championnat"),
                0,
                0,
                [],
                0,
                matchGenerationFormat,
                0,
                null,
                null,
                false);

    /// <summary>
    /// Builds a groups intent (empty groups + technical initial matchday + per-group capacity).
    /// Does not seed DrawRules — draw remains an optional post-birth mechanism.
    /// </summary>
    /// <param name="groupCount">Number of groups (≥ 2).</param>
    /// <param name="participantsPerGroup">
    /// Uniform places per group (≥ 2). Does not seed DrawRules / PotRules.
    /// </param>
    /// <param name="stageName">Optional stage name.</param>
    /// <param name="matchGenerationFormat">Single or double round-robin (default single).</param>
    /// <returns>Validated intent.</returns>
    public static StructureIntent Groups(
        int groupCount,
        int participantsPerGroup,
        string? stageName = null,
        MatchGenerationFormat matchGenerationFormat = MatchGenerationFormat.SingleRoundRobin) =>
        groupCount < 2
            ? throw new ApplicationFailureException(
                "Groups format requires at least two groups.",
                ApplicationErrorCodes.InvalidStructureIntent)
            : participantsPerGroup < 2
                ? throw new ApplicationFailureException(
                    "Groups format requires at least two places per group.",
                    ApplicationErrorCodes.InvalidStructureIntent)
                : Groups(
                    [.. Enumerable.Repeat(participantsPerGroup, groupCount)],
                    stageName,
                    matchGenerationFormat);

    /// <summary>
    /// Builds a groups intent with an explicit capacity per group.
    /// </summary>
    /// <param name="groupCapacities">Capacity of each group (≥ 2 each). Length is the group count (≥ 2).</param>
    /// <param name="stageName">Optional stage name.</param>
    /// <param name="matchGenerationFormat">Single or double round-robin (default single).</param>
    /// <returns>Validated intent.</returns>
    public static StructureIntent Groups(
        IReadOnlyList<int> groupCapacities,
        string? stageName = null,
        MatchGenerationFormat matchGenerationFormat = MatchGenerationFormat.SingleRoundRobin)
    {
        ArgumentNullException.ThrowIfNull(groupCapacities);

        if (groupCapacities.Count < 2)
        {
            throw new ApplicationFailureException(
                "Groups format requires at least two groups.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        if (groupCapacities.Any(capacity => capacity < 2))
        {
            throw new ApplicationFailureException(
                "Groups format requires at least two places per group.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        if (!Enum.IsDefined(matchGenerationFormat))
        {
            throw new ApplicationFailureException(
                $"Unknown match generation format '{matchGenerationFormat}'.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        var first = groupCapacities[0];
        var uniform = groupCapacities.All(capacity => capacity == first) ? first : 0;
        return new StructureIntent(
            StructureFormatKind.Groups,
            NormalizeStageName(stageName, "Phase de groupes"),
            groupCapacities.Count,
            uniform,
            [.. groupCapacities],
            0,
            matchGenerationFormat,
            0,
            null,
            null,
            false);
    }

    /// <summary>
    /// Builds a cup intent. Bracket size must be a power of two (no bye matrix).
    /// </summary>
    /// <param name="bracketSize">Slot count; must be a power of two in [2, 64].</param>
    /// <param name="stageName">Optional stage name.</param>
    /// <param name="competitionMaximumTeams">When set, validates bracket entry slots against this cap.</param>
    /// <returns>Validated intent.</returns>
    public static StructureIntent Cup(
        int bracketSize,
        string? stageName = null,
        int? competitionMaximumTeams = null)
    {
        if (bracketSize is < 2 or > 64 || !IsPowerOfTwo(bracketSize))
        {
            throw new ApplicationFailureException(
                "Cup V1 requires a bracket size that is a power of two between 2 and 64 (non-power-of-two cups are out of scope).",
                ApplicationErrorCodes.CupBracketNotPowerOfTwo);
        }

        if (competitionMaximumTeams is not { } maxTeams)
        {
            return new StructureIntent(
                StructureFormatKind.Cup,
                NormalizeStageName(stageName, "Coupe"),
                0,
                0,
                [],
                bracketSize,
                MatchGenerationFormat.SingleRoundRobin,
                0,
                null,
                null,
                false);
        }

        try
        {
            new EntryRules(1, maxTeams).EnsureCupBracketSizeFits(bracketSize);
        }
        catch (DomainException ex)
        {
            throw new ApplicationFailureException(
                ex.Message,
                RulesErrorCodes.EntryRulesInvalid,
                ApplicationErrorCategory.Conflict);
        }

        return new StructureIntent(
            StructureFormatKind.Cup,
            NormalizeStageName(stageName, "Coupe"),
            0,
            0,
            [],
            bracketSize,
            MatchGenerationFormat.SingleRoundRobin,
            0,
            null,
            null,
            false);
    }

    /// <summary>
    /// Builds a multi-round cup tree intent.
    /// </summary>
    /// <param name="firstRoundConfrontations">Confrontations at tour 1 (1–128).</param>
    /// <param name="roundCount">Competitive round count (1 to maximum halving prefix).</param>
    /// <param name="thirdPlaceEnabled">Whether to append a third-place match when structurally valid.</param>
    /// <param name="stageName">Optional stage name.</param>
    /// <param name="competitionMaximumTeams">When set, validates first-round entry slots against this cap.</param>
    public static StructureIntent CupTree(
        int firstRoundConfrontations,
        int roundCount,
        bool thirdPlaceEnabled,
        string? stageName = null,
        int? competitionMaximumTeams = null)
    {
        try
        {
            _ = CupShape.Create(firstRoundConfrontations, roundCount, thirdPlaceEnabled);
        }
        catch (DomainException ex)
        {
            throw new ApplicationFailureException(ex.Message, ApplicationErrorCodes.InvalidStructureIntent);
        }

        if (competitionMaximumTeams is not { } maxTeams)
        {
            return new StructureIntent(
                StructureFormatKind.Cup,
                NormalizeStageName(stageName, "Coupe"),
                0,
                0,
                [],
                firstRoundConfrontations * 2,
                MatchGenerationFormat.SingleRoundRobin,
                0,
                firstRoundConfrontations,
                roundCount,
                thirdPlaceEnabled);
        }

        {
            try
            {
                new EntryRules(1, maxTeams).EnsureCupTreeFirstRoundFits(firstRoundConfrontations);
            }
            catch (DomainException ex)
            {
                throw new ApplicationFailureException(
                    ex.Message,
                    RulesErrorCodes.EntryRulesInvalid,
                    ApplicationErrorCategory.Conflict);
            }
        }

        return new StructureIntent(
            StructureFormatKind.Cup,
            NormalizeStageName(stageName, "Coupe"),
            0,
            0,
            [],
            firstRoundConfrontations * 2,
            MatchGenerationFormat.SingleRoundRobin,
            0,
            firstRoundConfrontations,
            roundCount,
            thirdPlaceEnabled);
    }

    /// <summary>
    /// Builds a Swiss intent. Team count N is fixed at construction; matchdays of round 1 come from the cases.
    /// </summary>
    /// <param name="roundCount">Planned Swiss rounds K (≥ 1).</param>
    /// <param name="teamCount">Team count N (2 ≤ N ≤ entry-rules maximum).</param>
    /// <param name="stageName">Optional stage name.</param>
    /// <param name="competitionMaximumTeams">Competition entry-rules cap when known.</param>
    /// <returns>Validated intent.</returns>
    public static StructureIntent Swiss(
        int roundCount,
        int teamCount,
        string? stageName = null,
        int? competitionMaximumTeams = null) =>
        roundCount < 1
            ? throw new ApplicationFailureException(
                "Swiss format requires at least one round (SwissSettings.RoundCount).",
                ApplicationErrorCodes.InvalidStructureIntent)
            : teamCount is < SwissEntryRound.MinimumTeamCount or > EntryRules.MaxMaximumTeams
                ? throw new ApplicationFailureException(
                    $"Swiss team count must be between {SwissEntryRound.MinimumTeamCount} and {EntryRules.MaxMaximumTeams}.",
                    RulesErrorCodes.EntryRulesInvalid,
                    ApplicationErrorCategory.Conflict)
                : competitionMaximumTeams is { } maximum && teamCount > maximum
                    ? throw new ApplicationFailureException(
                        $"Swiss team count {teamCount} exceeds competition maximum teams {maximum}.",
                        RulesErrorCodes.EntryRulesInvalid,
                        ApplicationErrorCategory.Conflict)
                    : new StructureIntent(
                        StructureFormatKind.Swiss,
                        NormalizeStageName(stageName, "Swiss"),
                        0,
                        0,
                        [],
                        0,
                        MatchGenerationFormat.SingleRoundRobin,
                        roundCount,
                        null,
                        null,
                        false,
                        teamCount);

    private static string NormalizeStageName(string? stageName, string fallback) =>
        string.IsNullOrWhiteSpace(stageName) ? fallback : stageName.Trim();

    private static bool IsPowerOfTwo(int value) => value > 0 && (value & (value - 1)) == 0;
}
