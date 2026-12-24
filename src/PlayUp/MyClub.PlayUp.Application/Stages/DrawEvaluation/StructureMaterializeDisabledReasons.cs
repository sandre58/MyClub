// -----------------------------------------------------------------------
// <copyright file="StructureMaterializeDisabledReasons.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Minimal causal codes for Structure workspace materialize when the command is disabled (not terminal).
/// </summary>
public static class StructureMaterializeDisabledReasons
{
    public const string StructureNotMutable = "StructureNotMutable";
    public const string NoDeterminedConfrontations = "NoDeterminedConfrontations";
    public const string PhaseRosterIncomplete = "PhaseRosterIncomplete";
    public const string GroupsNotReady = "GroupsNotReady";
    public const string NoEligibleConfrontations = "NoEligibleConfrontations";
    public const string DrawObsoleteForConsumption = "DrawObsoleteForConsumption";
    public const string StageNotReady = "StageNotReady";
}
