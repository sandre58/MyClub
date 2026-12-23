// -----------------------------------------------------------------------
// <copyright file="GenerateScheduleInput.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Domain scheduling inputs for <see cref="GenerateSchedule.Execute"/>.
/// </summary>
public sealed record GenerateScheduleInput(
    Stage Stage,
    IReadOnlyList<MatchPlacement> ExistingPlacements,
    IReadOnlyList<MatchId> TargetMatchIds,
    Horizon Horizon,
    TimeGranularity TimeGranularity,
    IReadOnlyList<MatchSchedulingContext> Matches,
    IReadOnlyList<ResourceSchedulingContext> Resources,
    MinimumGapBetweenMatches? MinimumGapBetweenMatches = null,
    IReadOnlyList<Precedence>? Precedences = null,
    IReadOnlyList<SameStart>? SameStarts = null,
    IReadOnlyList<MinimumSeparation>? MinimumSeparations = null,
    SearchBudget? SearchBudget = null,
    IReadOnlyList<ScheduleAssignment>? ExistingAssignments = null);
