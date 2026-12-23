// -----------------------------------------------------------------------
// <copyright file="StructureRequestMapper.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;

namespace MyClub.PlayUp.Host;

/// <summary>
/// Maps Structure HTTP contracts to Application commands (no business logic).
/// </summary>
public static class StructureRequestMapper
{
    /// <summary>
    /// Maps <see cref="ConfigureStructureRequest"/> to <see cref="StructureIntent"/>.
    /// </summary>
    /// <param name="request">HTTP configure body.</param>
    /// <param name="competitionMaximumTeams">When set, validates cup entry slots against this cap.</param>
    public static StructureIntent ToStructureIntent(
        ConfigureStructureRequest request,
        int? competitionMaximumTeams = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ToStructureIntent(
            request.Format,
            request.StageName,
            request.GroupCount,
            request.ParticipantsPerGroup,
            request.GroupCapacities,
            request.BracketSize,
            request.FirstRoundConfrontations,
            request.RoundCount,
            request.ThirdPlace,
            request.MatchGenerationFormat,
            request.SwissRoundCount,
            request.SwissTeamCount,
            competitionMaximumTeams);
    }

    /// <summary>
    /// Maps <see cref="AddCompetitionStageRequest"/> to <see cref="StructureIntent"/>.
    /// </summary>
    /// <param name="request">HTTP add-stage body.</param>
    /// <param name="competitionMaximumTeams">When set, validates cup entry slots against this cap.</param>
    public static StructureIntent ToStructureIntent(
        AddCompetitionStageRequest request,
        int? competitionMaximumTeams = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ToStructureIntent(
            request.Format,
            request.Name,
            request.GroupCount,
            request.ParticipantsPerGroup,
            request.GroupCapacities,
            request.BracketSize,
            request.FirstRoundConfrontations,
            request.RoundCount,
            request.ThirdPlace,
            request.MatchGenerationFormat,
            request.SwissRoundCount,
            request.SwissTeamCount,
            competitionMaximumTeams);
    }

    /// <summary>
    /// Maps <see cref="InsertCompetitionStageRequest"/> birth fields to <see cref="StructureIntent"/>.
    /// </summary>
    /// <param name="request">HTTP insert-stage body.</param>
    /// <param name="competitionMaximumTeams">When set, validates cup entry slots against this cap.</param>
    public static StructureIntent ToStructureIntent(
        InsertCompetitionStageRequest request,
        int? competitionMaximumTeams = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ToStructureIntent(
            request.Format,
            request.Name,
            request.GroupCount,
            request.ParticipantsPerGroup,
            request.GroupCapacities,
            request.BracketSize,
            request.FirstRoundConfrontations,
            request.RoundCount,
            request.ThirdPlace,
            request.MatchGenerationFormat,
            request.SwissRoundCount,
            request.SwissTeamCount,
            competitionMaximumTeams);
    }

    /// <summary>
    /// Maps a Before/After wire token to <see cref="StageInsertPosition"/>.
    /// </summary>
    /// <param name="position">HTTP position token.</param>
    /// <returns>The application position.</returns>
    public static StageInsertPosition ToStageInsertPosition(string? position)
    {
        if (string.IsNullOrWhiteSpace(position))
        {
            throw new ApplicationFailureException(
                "Position is required (Before or After).",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        var token = position.Trim();
        return token.Equals("Before", StringComparison.OrdinalIgnoreCase)
            ? StageInsertPosition.Before
            : token.Equals("After", StringComparison.OrdinalIgnoreCase)
                ? StageInsertPosition.After
                : throw new ApplicationFailureException(
                    $"Unknown stage insert position '{position}'. Expected Before or After.",
                    ApplicationErrorCodes.InvalidStructureIntent);
    }

    /// <summary>
    /// Maps <see cref="SetCompetitionStageOrderRequest.StageIds"/> to domain ids.
    /// </summary>
    /// <param name="request">HTTP reorder body.</param>
    /// <returns>Stage ids in the requested order.</returns>
    public static IReadOnlyList<StageId> ToOrderedStageIds(SetCompetitionStageOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.StageIds is null
            ? throw new ApplicationFailureException(
                "StageIds is required.",
                ApplicationErrorCodes.InvalidStructureIntent)
            : [.. request.StageIds.Select(id => new StageId(id))];
    }

    /// <summary>
    /// Maps <see cref="RebuildStageStructureRequest"/> to <see cref="StructureIntent"/>.
    /// </summary>
    /// <param name="request">HTTP rebuild body.</param>
    /// <param name="currentStageName">
    /// Current stage name when <see cref="RebuildStageStructureRequest.StageName"/> is
    /// omitted.
    /// </param>
    /// <param name="competitionMaximumTeams">When set, validates cup entry slots against this cap.</param>
    public static StructureIntent ToStructureIntent(
        RebuildStageStructureRequest request,
        string currentStageName,
        int? competitionMaximumTeams = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ToStructureIntent(
            request.Format,
            string.IsNullOrWhiteSpace(request.StageName) ? currentStageName : request.StageName,
            request.GroupCount,
            request.ParticipantsPerGroup,
            request.GroupCapacities,
            request.BracketSize,
            request.FirstRoundConfrontations,
            request.RoundCount,
            request.ThirdPlace,
            request.MatchGenerationFormat,
            request.SwissRoundCount,
            request.SwissTeamCount,
            competitionMaximumTeams);
    }

    private static StructureIntent ToStructureIntent(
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

        return
            format.Equals("Championship", StringComparison.OrdinalIgnoreCase) || format.Equals("Championnat", StringComparison.OrdinalIgnoreCase) ? StructureIntent.Championship(stageName, matchGenerationFormat) : format.Equals("Groups", StringComparison.OrdinalIgnoreCase) || format.Equals("Groupes", StringComparison.OrdinalIgnoreCase) ? groupCapacities is not { Length: > 0 } ? groupCount is null || participantsPerGroup is null ? throw new ApplicationFailureException( "Groups format requires GroupCount and ParticipantsPerGroup, or GroupCapacities.", ApplicationErrorCodes.InvalidStructureIntent) : StructureIntent.Groups( groupCount.Value, participantsPerGroup.Value, stageName, matchGenerationFormat) : groupCount is { } declaredCount && declaredCount != groupCapacities.Length ? throw new ApplicationFailureException( "Groups format GroupCount must match GroupCapacities length.", ApplicationErrorCodes.InvalidStructureIntent) : StructureIntent.Groups(groupCapacities, stageName, matchGenerationFormat) : format.Equals("Cup", StringComparison.OrdinalIgnoreCase) || format.Equals("Coupe", StringComparison.OrdinalIgnoreCase) ? StructureIntentCupResolver.Resolve( stageName, bracketSize, firstRoundConfrontations, roundCount, thirdPlace, competitionMaximumTeams) : !format.Equals("Swiss", StringComparison.OrdinalIgnoreCase) ? throw new ApplicationFailureException( $"Unknown structure format '{formatRaw}'. Expected Championship, Groups, Cup, or Swiss.", ApplicationErrorCodes.InvalidStructureIntent) : swissRoundCount is null ? throw new ApplicationFailureException("Swiss format requires SwissRoundCount (≥ 1).", ApplicationErrorCodes.InvalidStructureIntent) : swissTeamCount is null ? throw new ApplicationFailureException( "Swiss format requires SwissTeamCount (2 ≤ N ≤ entry-rules maximum).", ApplicationErrorCodes.InvalidStructureIntent) : StructureIntent.Swiss( swissRoundCount.Value, swissTeamCount.Value, stageName, competitionMaximumTeams);
    }

    /// <summary>
    /// Maps <see cref="ReplaceRegulationRequest"/> to Domain <see cref="Regulation"/>.
    /// </summary>
    /// <param name="request">HTTP replace body.</param>
    /// <param name="existingDisciplinaryRules">
    /// Current competition disciplinary rules — used when <see cref="ReplaceRegulationRequest.AllowedTypes"/> is omitted.
    /// </param>
    /// <param name="existingStandingRules">
    /// Current competition standing defaults — used when <see cref="ReplaceRegulationRequest.HeadToHeadMode"/> is omitted.
    /// </param>
    public static Regulation ToRegulation(
        ReplaceRegulationRequest request,
        DisciplinaryRules existingDisciplinaryRules,
        StandingRules existingStandingRules)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(existingDisciplinaryRules);
        ArgumentNullException.ThrowIfNull(existingStandingRules);

        return RequestedRuleValue.Build(
            () => BuildRegulation(request, existingDisciplinaryRules, existingStandingRules));
    }

    private static Regulation BuildRegulation(
        ReplaceRegulationRequest request,
        DisciplinaryRules existingDisciplinaryRules,
        StandingRules existingStandingRules)
    {
        var disciplinary = request.AllowedTypes is null
            ? existingDisciplinaryRules
            : new DisciplinaryRules(request.AllowedTypes);

        ExtraTimePolicy? extraTime = null;
        if (request.HasExtraTime)
        {
            if (request.ExtraTimeDurationPerPeriod is null || request.ExtraTimeNumberOfPeriods is null)
            {
                throw new ApplicationFailureException(
                    "HasExtraTime requires ExtraTimeDurationPerPeriod and ExtraTimeNumberOfPeriods.",
                    ApplicationErrorCodes.InvalidStructureIntent);
            }

            extraTime = new ExtraTimePolicy(
                request.ExtraTimeDurationPerPeriod.Value,
                request.ExtraTimeNumberOfPeriods.Value);
        }

        PenaltyShootoutPolicy? shootout = null;
        if (request.HasPenaltyShootout)
        {
            if (request.PenaltyInitialKicksPerTeam is null)
            {
                throw new ApplicationFailureException(
                    "HasPenaltyShootout requires PenaltyInitialKicksPerTeam.",
                    ApplicationErrorCodes.InvalidStructureIntent);
            }

            shootout = new PenaltyShootoutPolicy(request.PenaltyInitialKicksPerTeam.Value);
        }

        var criteria = request.RankingCriteria is { Count: > 0 } ? request.RankingCriteria : [RankingCriterion.Points, RankingCriterion.GoalDifference, RankingCriterion.GoalsFor, RankingCriterion.HeadToHead];
        return new Regulation(
            ToEntryRules(request),
            new MatchRules(
                new MatchDuration(
                    request.DurationPerPeriod,
                    request.NumberOfPeriods,
                    request.HalfTimeDuration),
                new AdministrativeResultPolicy(request.ForfeitWinnerGoals, request.ForfeitLoserGoals),
                extraTime,
                shootout),
            new StandingRules(
                new PointsPolicy(request.WinPoints, request.DrawPoints, request.LossPoints),
                criteria,
                request.HeadToHeadMode ?? existingStandingRules.HeadToHeadMode),
            disciplinary);
    }

    private static EntryRules ToEntryRules(ReplaceRegulationRequest request)
    {
        try
        {
            return new EntryRules(request.MinimumTeams, request.MaximumTeams);
        }
        catch (DomainException ex)
        {
            throw new ApplicationFailureException(ex.Message, ApplicationErrorCodes.EntryRulesOutOfRange, ex);
        }
    }

    /// <summary>
    /// Maps <see cref="ReplaceStageStandingRulesRequest"/> to Domain <see cref="StandingRules"/>.
    /// </summary>
    /// <param name="request">HTTP replace body.</param>
    /// <param name="existingStandingRules">
    /// Current stage standing rules — used when <see cref="ReplaceStageStandingRulesRequest.HeadToHeadMode"/> is omitted.
    /// </param>
    public static StandingRules ToStageStandingRules(
        ReplaceStageStandingRulesRequest request,
        StandingRules? existingStandingRules)
    {
        ArgumentNullException.ThrowIfNull(request);

        var headToHeadMode = request.HeadToHeadMode
            ?? existingStandingRules?.HeadToHeadMode
            ?? HeadToHeadMode.SinglePass;
        return RequestedRuleValue.Build(
            () => new StandingRules(
                new PointsPolicy(request.WinPoints, request.DrawPoints, request.LossPoints),
                request.RankingCriteria ?? [],
                headToHeadMode));
    }

    /// <summary>
    /// Maps <see cref="ReplaceStageMatchRulesRequest"/> to <see cref="MatchRules"/>.
    /// </summary>
    public static MatchRules ToMatchRules(ReplaceStageMatchRulesRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return RequestedRuleValue.Build(() => BuildMatchRules(request));
    }

    /// <summary>
    /// Maps tie-format body fields to <see cref="TieFormat"/>.
    /// </summary>
    public static TieFormat ToTieFormat(
        int numberOfLegs,
        bool hasAwayGoalsRule,
        bool hasExtraTimeRule,
        bool hasPenaltyShootoutRule) =>
        RequestedRuleValue.Build(
            () => new TieFormat(
                numberOfLegs,
                numberOfLegs == TieFormat.TwoLegs,
                hasAwayGoalsRule ? new AwayGoalsRule() : null,
                hasExtraTimeRule ? new ExtraTimeRule() : null,
                hasPenaltyShootoutRule ? new PenaltyShootoutRule() : null));

    /// <summary>
    /// Maps draw-rules body fields to <see cref="DrawRules"/>.
    /// </summary>
    public static DrawRules ToDrawRules(DrawMode mode, int? numberOfSeeds, int? numberOfPots) =>
        RequestedRuleValue.Build(
            () => new DrawRules(
                mode,
                numberOfSeeds is null ? null : new SeedingRules(numberOfSeeds.Value),
                numberOfPots is null ? null : new PotRules(numberOfPots.Value)));

    private static MatchRules BuildMatchRules(ReplaceStageMatchRulesRequest request)
    {
        ExtraTimePolicy? extraTime = null;
        if (request.HasExtraTime)
        {
            if (request.ExtraTimeDurationPerPeriod is null || request.ExtraTimeNumberOfPeriods is null)
            {
                throw new ApplicationFailureException(
                    "HasExtraTime requires ExtraTimeDurationPerPeriod and ExtraTimeNumberOfPeriods.",
                    ApplicationErrorCodes.InvalidStructureIntent);
            }

            extraTime = new ExtraTimePolicy(
                request.ExtraTimeDurationPerPeriod.Value,
                request.ExtraTimeNumberOfPeriods.Value);
        }

        PenaltyShootoutPolicy? shootout = null;
        if (!request.HasPenaltyShootout)
        {
            return new MatchRules(
                new MatchDuration(
                    request.DurationPerPeriod,
                    request.NumberOfPeriods,
                    request.HalfTimeDuration),
                new AdministrativeResultPolicy(request.ForfeitWinnerGoals, request.ForfeitLoserGoals),
                extraTime,
                shootout);
        }

        if (request.PenaltyInitialKicksPerTeam is null)
        {
            throw new ApplicationFailureException(
                "HasPenaltyShootout requires PenaltyInitialKicksPerTeam.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        shootout = new PenaltyShootoutPolicy(request.PenaltyInitialKicksPerTeam.Value);

        return new MatchRules(
            new MatchDuration(
                request.DurationPerPeriod,
                request.NumberOfPeriods,
                request.HalfTimeDuration),
            new AdministrativeResultPolicy(request.ForfeitWinnerGoals, request.ForfeitLoserGoals),
            extraTime,
            shootout);
    }

    private static MatchGenerationFormat ParseMatchGenerationFormat(string? value) => string.IsNullOrWhiteSpace(value) ? MatchGenerationFormat.SingleRoundRobin : Enum.TryParse<MatchGenerationFormat>(value.Trim(), true, out var parsed) && Enum.IsDefined(parsed) ? parsed : throw new ApplicationFailureException( $"Unknown MatchGenerationFormat '{value}'. Expected SingleRoundRobin or DoubleRoundRobin.", ApplicationErrorCodes.InvalidStructureIntent);
}
