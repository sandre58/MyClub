// -----------------------------------------------------------------------
// <copyright file="ResolutionVisualRecetteChecks.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Checks on the seven <c>resolution-visual-recette</c> competitions, whatever the store (PostgreSQL or in
/// memory): the Structure view's resolution occupants, and cup schematics.
/// </summary>
internal static class ResolutionVisualRecetteChecks
{
    /// <summary>Every competition the scenario seeds.</summary>
    public static readonly string[] Names =
    [
        ResolutionVisualRecetteNames.QualRuleSlot,
        ResolutionVisualRecetteNames.UpstreamScoreSlot,
        ResolutionVisualRecetteNames.AmontPerimeCascade,
        ResolutionVisualRecetteNames.IndeterminateQual,
        ResolutionVisualRecetteNames.QualRulePopulation,
        ResolutionVisualRecetteNames.QualRuleGroup,
        ResolutionVisualRecetteNames.WithdrawnOccupant
    ];

    /// <summary>Runs the check that matches the competition's name.</summary>
    /// <param name="competition">Seeded competition.</param>
    /// <param name="stages">Its stages, loaded for update.</param>
    /// <param name="drawsByStage">Draws of those stages.</param>
    /// <param name="matches">Its matches, loaded for update.</param>
    public static void Check(Competition competition, IReadOnlyList<Stage> stages, IReadOnlyDictionary<StageId, StageDraws> drawsByStage, IReadOnlyList<Match> matches)
    {
        var summaries = matches.GroupBy(match => match.StageId).ToDictionary(
            group => group.Key,
            group => (IReadOnlyList<MatchSummaryRow>)[
                .. group.Select(match => new MatchSummaryRow(
                    match.Id,
                    match.StageId,
                    match.Status,
                    match.HomeEntryId,
                    match.AwayEntryId,
                    match.Result,
                    match.HasObservedLive))
            ]);
        var view = StructureViewAssembler.Assemble(competition, stages, drawsByStage, new Dictionary<StageId, StageStandingPenalties>(), matchSummariesByStage: summaries);
        switch (competition.Name.Value)
        {
            case ResolutionVisualRecetteNames.QualRuleSlot:
                CupHasPlaces(competition, stages, drawsByStage, summaries, "Terminal", "S1");
                Stale(Occupant(view, "Terminal", "S1"), StructureResolutionStalenessCause.RegleQualification);
                break;
            case ResolutionVisualRecetteNames.UpstreamScoreSlot:
                Stale(Occupant(view, "Terminal", "S1"), StructureResolutionStalenessCause.ResultatAmont);
                break;
            case ResolutionVisualRecetteNames.AmontPerimeCascade:
                CupHasPlaces(competition, stages, drawsByStage, summaries, "Phase C", "S1");
                Occupant(view, "Phase B", "S1").State.Should().Be(StructureResolutionFreshness.Perime);
                Stale(Occupant(view, "Phase C", "S1"), StructureResolutionStalenessCause.AmontPerime);
                break;
            case ResolutionVisualRecetteNames.IndeterminateQual:
                CupHasPlaces(competition, stages, drawsByStage, summaries, "Terminal", "S1");
                Occupant(view, "Terminal", "S1").State.Should().Be(StructureResolutionFreshness.Indetermine);
                break;
            case ResolutionVisualRecetteNames.QualRulePopulation:
                CupHasPlaces(competition, stages, drawsByStage, summaries, "Knockout", "S1", "S2");
                AllStale(
                    view,
                    "Knockout",
                    occupant => occupant.ProvenanceKind == ResolutionProvenanceKind.Qualification);
                break;
            case ResolutionVisualRecetteNames.QualRuleGroup:
                AllStale(
                    view,
                    "Poules destination",
                    occupant => occupant.Target == StructureResolutionOccupantTarget.Group);
                break;
            case ResolutionVisualRecetteNames.WithdrawnOccupant:
                competition.Entries.Should().ContainSingle(entry => entry.Status == EntryStatus.Withdrawn);
                break;
            default:
                throw new InvalidOperationException($"Unexpected competition '{competition.Name.Value}'.");
        }
    }

    private static StructureResolutionOccupantDto Occupant(StructureViewDto view, string stageName, string slotKey) =>
        view.Stages.Single(stage => stage.Name == stageName)
            .ResolutionOccupants!
            .Single(occupant => occupant.SlotKey == slotKey);

    private static void Stale(StructureResolutionOccupantDto occupant, StructureResolutionStalenessCause cause)
    {
        occupant.State.Should().Be(StructureResolutionFreshness.Perime);
        occupant.StalenessCause.Should().Be(cause);
    }

    private static void AllStale(
        StructureViewDto view,
        string stageName,
        Func<StructureResolutionOccupantDto, bool> filter)
    {
        var occupants = (view.Stages.Single(stage => stage.Name == stageName).ResolutionOccupants ?? [])
            .Where(filter)
            .ToArray();
        occupants.Should().NotBeEmpty();
        occupants.Should().OnlyContain(occupant =>
            occupant.State == StructureResolutionFreshness.Perime
            && occupant.StalenessCause == StructureResolutionStalenessCause.RegleQualification);
    }

    private static void CupHasPlaces(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> summaries,
        string stageName,
        params string[] slotKeys)
    {
        var place = stages.Single(stage => stage.Name.Value == stageName);
        var schematic = StageSchematicAssembler.Assemble(
            place,
            drawsByStage.For(place.Id),
            competition,
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: summaries);
        schematic.FormatKind.Should().Be(StructureFormatKind.Cup);
        foreach (var slotKey in slotKeys)
        {
            schematic.Cases.Should().Contain(schematicCaseDto =>
                schematicCaseDto.FormPosition.Kind == StageSchematicAssembler.FormKindCupSlot
                && schematicCaseDto.FormPosition.SlotKey == slotKey);
        }
    }
}
