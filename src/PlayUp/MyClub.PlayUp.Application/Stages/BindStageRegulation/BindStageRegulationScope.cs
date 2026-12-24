// -----------------------------------------------------------------------
// <copyright file="BindStageRegulationScope.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Heritable regulation bundle rebound from Competition defaults onto a stage.
/// </summary>
public enum BindStageRegulationScope
{
    /// <summary>Match bundle: duration, extra time, shootout, administrative result.</summary>
    Match = 0,

    /// <summary>Standing bundle: points and ranking criteria.</summary>
    Standing = 1
}
