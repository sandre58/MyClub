// -----------------------------------------------------------------------
// <copyright file="StageRegulation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Stage regulation value object: materialized phase rules (independent from <see cref="Regulation"/>).
/// Active families: match, optional standing (required when the phase classifies), optional draw /
/// qualification / progression / placement-award rules and default <see cref="TieFormat"/>.
/// </summary>
/// <remarks>
/// <see cref="StandingRules"/> is nullable for the two valid states only: classifying → non-null;
/// non-classifying (Cup/KO) → null. Null is not a free-form optional everywhere — topology invariants live on
/// <c>Stage</c>.
/// </remarks>
public sealed record StageRegulation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StageRegulation"/> class.
    /// </summary>
    /// <param name="matchRules">How an individual match is played in this stage.</param>
    /// <param name="standingRules">
    /// How standings are calculated when this stage classifies; <see langword="null" /> for non-classifying phases.
    /// </param>
    /// <param name="tieFormat">Default tie format copied to rounds on add; <see langword="null" /> when absent.</param>
    /// <param name="drawRules">Draw parameters when the stage uses a draw; <see langword="null" /> when absent.</param>
    /// <param name="qualificationRules">
    /// Ranking-based routing when participants leave this stage; <see langword="null" /> when
    /// absent.
    /// </param>
    /// <param name="progressionRules">Fixture/Tie outcome routing to slots; <see langword="null" /> when absent.</param>
    /// <param name="placementAwardRules">Fixture/Tie outcome awards of final ranks; <see langword="null" /> when absent.</param>
    public StageRegulation(
        MatchRules matchRules,
        StandingRules? standingRules = null,
        TieFormat? tieFormat = null,
        DrawRules? drawRules = null,
        QualificationRules? qualificationRules = null,
        ProgressionRules? progressionRules = null,
        PlacementAwardRules? placementAwardRules = null)
    {
        ArgumentNullException.ThrowIfNull(matchRules);

        MatchRules = matchRules;
        StandingRules = standingRules;
        TieFormat = tieFormat;
        DrawRules = drawRules;
        QualificationRules = qualificationRules;
        ProgressionRules = progressionRules;
        PlacementAwardRules = placementAwardRules;
    }

    /// <summary>
    /// Gets the match rules.
    /// </summary>
    public MatchRules MatchRules { get; private init; }

    /// <summary>
    /// Gets the standing rules when this stage classifies; otherwise <see langword="null" />.
    /// Canonical runtime signal for standings applicability (do not re-derive “classifying” in reads).
    /// </summary>
    public StandingRules? StandingRules { get; private init; }

    /// <summary>
    /// Gets the default tie format for rounds when present; otherwise <see langword="null" />.
    /// </summary>
    public TieFormat? TieFormat { get; private init; }

    /// <summary>
    /// Gets a value indicating whether an explicit default tie format was stored on the regulation (not living
    /// inheritance).
    /// </summary>
    public bool HasExplicitTieFormatDefault => TieFormat is not null;

    /// <summary>
    /// Gets the draw rules when present; otherwise <see langword="null" />.
    /// </summary>
    public DrawRules? DrawRules { get; private init; }

    /// <summary>
    /// Gets the qualification rules when present; otherwise <see langword="null" />.
    /// </summary>
    public QualificationRules? QualificationRules { get; private init; }

    /// <summary>
    /// Gets the progression rules when present; otherwise <see langword="null" />.
    /// </summary>
    public ProgressionRules? ProgressionRules { get; private init; }

    /// <summary>
    /// Gets the placement award rules when present; otherwise <see langword="null" />.
    /// </summary>
    public PlacementAwardRules? PlacementAwardRules { get; private init; }

    /// <summary>
    /// Materializes a stage regulation from a competition regulation.
    /// Shares the competition's immutable match rules; seeds standing from competition defaults only when
    /// <paramref name="isClassifyingPhase" /> is <see langword="true" />.
    /// </summary>
    /// <param name="competitionRegulation">The source competition regulation.</param>
    /// <param name="isClassifyingPhase">
    /// When <see langword="true" />, copies competition standing defaults .
    /// When <see langword="false" /> (Cup/KO), standing remains absent.
    /// </param>
    /// <returns>A new stage regulation.</returns>
    public static StageRegulation MaterializeFrom(Regulation competitionRegulation, bool isClassifyingPhase = true)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);

        return new StageRegulation(
            competitionRegulation.MatchRules,
            isClassifyingPhase ? competitionRegulation.StandingRules : null);
    }

    /// <summary>
    /// Returns a copy with replaced match rules.
    /// </summary>
    /// <param name="matchRules">The new match rules.</param>
    /// <returns>A new stage regulation.</returns>
    public StageRegulation WithMatchRules(MatchRules matchRules)
    {
        ArgumentNullException.ThrowIfNull(matchRules);
        return this with { MatchRules = matchRules };
    }

    /// <summary>
    /// Returns a copy with replaced standing rules.
    /// </summary>
    /// <param name="standingRules">The new standing rules, or <see langword="null" /> to clear.</param>
    /// <returns>A new stage regulation.</returns>
    public StageRegulation WithStandingRules(StandingRules? standingRules) =>
        this with { StandingRules = standingRules };

    /// <summary>
    /// Returns a copy with replaced default tie format.
    /// </summary>
    /// <param name="tieFormat">The new default tie format, or <see langword="null" />.</param>
    /// <returns>A new stage regulation.</returns>
    public StageRegulation WithTieFormat(TieFormat? tieFormat) =>
        this with { TieFormat = tieFormat };

    /// <summary>
    /// Returns a copy with replaced draw rules.
    /// </summary>
    /// <param name="drawRules">The new draw rules, or <see langword="null" />.</param>
    /// <returns>A new stage regulation.</returns>
    public StageRegulation WithDrawRules(DrawRules? drawRules) =>
        this with { DrawRules = drawRules };

    /// <summary>
    /// Returns a copy with replaced qualification rules.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null" />.</param>
    /// <returns>A new stage regulation.</returns>
    public StageRegulation WithQualificationRules(QualificationRules? qualificationRules) =>
        this with { QualificationRules = qualificationRules };

    /// <summary>
    /// Returns a copy with replaced progression rules.
    /// </summary>
    /// <param name="progressionRules">The new progression rules, or <see langword="null" />.</param>
    /// <returns>A new stage regulation.</returns>
    public StageRegulation WithProgressionRules(ProgressionRules? progressionRules) =>
        this with { ProgressionRules = progressionRules };

    /// <summary>
    /// Returns a copy with replaced placement award rules.
    /// </summary>
    /// <param name="placementAwardRules">The new placement award rules, or <see langword="null" />.</param>
    /// <returns>A new stage regulation.</returns>
    public StageRegulation WithPlacementAwardRules(PlacementAwardRules? placementAwardRules) =>
        this with { PlacementAwardRules = placementAwardRules };
}
