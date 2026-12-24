// -----------------------------------------------------------------------
// <copyright file="FreshnessActionsRecetteChecks.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Tests;

/// <summary>
/// Checks on the <c>freshness-actions-recette</c> competition, whatever the store (PostgreSQL or in memory):
/// the product's freshness detector and needs-attention rows on each phase's first place.
/// </summary>
internal static class FreshnessActionsRecetteChecks
{
    /// <summary>First place of each knockout phase: the qualified or progressed occupant.</summary>
    private const string FirstPlace = "S1";

    /// <summary>Checks the occupants' freshness and the attention rows.</summary>
    /// <param name="competition">Seeded competition.</param>
    /// <param name="stages">Its stages.</param>
    /// <param name="drawsByStage">Draws of those stages.</param>
    /// <param name="matches">Its matches.</param>
    public static void Check(Competition competition, IReadOnlyList<Stage> stages, IReadOnlyDictionary<StageId, StageDraws> drawsByStage, IReadOnlyList<Match> matches)
    {
        stages.Should().OnlyContain(stage => stage.Status != StageStatus.Completed);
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
        var byStage = ResolutionFreshnessDetector.Evaluate(competition, stages, drawsByStage, summaries, new Dictionary<StageId, StageStandingPenalties>());

        var tableau = first("Tableau");
        tableau.State.Should().Be(StructureResolutionFreshness.Perime);
        tableau.StalenessCause.Should().Be(StructureResolutionStalenessCause.ResultatAmont);
        tableau.ProvenanceKind.Should().Be(ResolutionProvenanceKind.Qualification);
        tableau.CascadeReplaceable.Should().BeTrue("the e2e spec opens Remplacer from it");
        var aval = first("Aval");
        aval.StalenessCause.Should().Be(StructureResolutionStalenessCause.AmontPerime);
        aval.UpstreamStageId.Should().Be(StageId(stages, "Tableau"));
        Indeterminate(first("Classement"), StructureResolutionIndeterminacyCause.SelectionVide);
        Indeterminate(first("Condition"), StructureResolutionIndeterminacyCause.ConditionNonRemplie);
        var drawn = first("A départager");
        Indeterminate(drawn, StructureResolutionIndeterminacyCause.Egalite);
        drawn.ActionMatchId.Should().NotBeNull();

        var attention = NeedsAttentionAssembler.Assemble(
            competition,
            stages,
            drawsByStage,
            matches.GroupBy(match => match.StageId)
                .ToDictionary(group => group.Key, group => (IReadOnlyList<Match>)[.. group]),
            new Dictionary<StageId, StageStandingPenalties>());
        attention.Items.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceResolutionPerime
            && item.TargetType == "Slot"
            && item.TargetId!.StartsWith($"{StageId(stages, "Tableau")}:", StringComparison.Ordinal)
            && item.Params != null
            && item.Params[NeedsAttentionAssembler.QualificationCoalescedParam] == bool.TrueString);
        attention.Items.Should().NotContain(item =>
            item.Source == NeedsAttentionAssembler.SourceQualificationConflict
            && item.TargetId != null
            && item.TargetId.StartsWith($"{StageId(stages, "Tableau")}:", StringComparison.Ordinal));
        attention.Items.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceResolutionPerime
            && item.TargetId == StageId(stages, "Aval").ToString());
        foreach (var name in new[] { "Classement", "Condition", "A départager" })
        {
            attention.Items.Should().Contain(
                item => item.Source == NeedsAttentionAssembler.SourceResolutionIndetermine
                        && item.TargetId == StageId(stages, name).ToString(),
                name);
        }

        return;

        StructureResolutionOccupantDto first(string stageName) =>
            byStage[StageId(stages, stageName)].Single(occupant => occupant.SlotKey == FirstPlace);
    }

    private static void Indeterminate(StructureResolutionOccupantDto occupant,
        StructureResolutionIndeterminacyCause cause)
    {
        occupant.State.Should().Be(StructureResolutionFreshness.Indetermine);
        occupant.IndeterminacyCause.Should().Be(cause);
        occupant.Releasable.Should().BeTrue();
    }

    private static Guid StageId(IEnumerable<Stage> stages, string name) =>
        stages.Single(stage => stage.Name.Value == name).Id.Value;
}
