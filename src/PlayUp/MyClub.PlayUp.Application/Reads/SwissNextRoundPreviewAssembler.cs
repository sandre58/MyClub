// -----------------------------------------------------------------------
// <copyright file="SwissNextRoundPreviewAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Assembles Swiss next-round readiness and preview wire shapes.
/// </summary>
public static class SwissNextRoundPreviewAssembler
{
    /// <summary>
    /// Maps planning evaluation to the shared readiness DTO.
    /// </summary>
    public static SwissGenerateNextRoundReadinessDto ToReadinessDto(SwissGenerateNextRoundEvaluation evaluation) =>
        new(
            evaluation.Ready,
            evaluation.BlockerCodes,
            evaluation.NextRoundIndex,
            evaluation.GeneratedRoundCount,
            evaluation.PlannedRoundCount);

    /// <summary>
    /// Builds a preview from the same planning inputs as <see cref="GenerateNextRound"/>.
    /// </summary>
    public static SwissNextRoundPreviewDto AssemblePreview(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> existingMatches,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(existingMatches);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var evaluation = SwissNextRoundPlanning.Evaluate(competition, stage, existingMatches, competitionStages);
        if (!evaluation.Ready)
        {
            return new SwissNextRoundPreviewDto(
                false,
                evaluation.BlockerCodes,
                evaluation.NextRoundIndex,
                evaluation.GeneratedRoundCount,
                evaluation.PlannedRoundCount,
                [],
                null,
                null);
        }

        var participants = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage);
        var pairing = SwissNextRoundPlanning.BuildPairingForNextRound(
            competition,
            stage,
            existingMatches,
            participants,
            competitionStages,
            evaluation.NextRoundIndex);
        var plan = SwissNextRoundPlanning.BuildPlan(
            competition,
            stage,
            existingMatches,
            participants);

        var names = EntryDisplayNames.ToMap(competition);
        var pairs = pairing.Pairings
            .Select(pair => new SwissNextRoundPreviewPairDto(
                pair.HomeEntryId.Value,
                EntryDisplayNames.Resolve(names, pair.HomeEntryId) ?? pair.HomeEntryId.Value.ToString(),
                pair.AwayEntryId.Value,
                EntryDisplayNames.Resolve(names, pair.AwayEntryId) ?? pair.AwayEntryId.Value.ToString()))
            .ToArray();

        SwissNextRoundPreviewByeDto? bye = pairing.ByeEntryId is { } byeEntry
            ? new SwissNextRoundPreviewByeDto(
                byeEntry.Value,
                EntryDisplayNames.Resolve(names, byeEntry) ?? byeEntry.Value.ToString())
            : null;

        var fingerprint = SwissNextRoundPlanning.ComputeFingerprint(evaluation.NextRoundIndex, pairing);

        IReadOnlyList<SwissNextRoundPreviewStandingDto>? standings = plan.HasFinishedMatches
            ? plan.Standings
                .OrderBy(row => row.Position)
                .Select(row => new SwissNextRoundPreviewStandingDto(
                    row.EntryId.Value,
                    row.Position,
                    row.Points))
                .ToArray()
            : null;

        return new SwissNextRoundPreviewDto(
            true,
            [],
            evaluation.NextRoundIndex,
            evaluation.GeneratedRoundCount,
            evaluation.PlannedRoundCount,
            pairs,
            bye,
            fingerprint,
            standings);
    }
}
