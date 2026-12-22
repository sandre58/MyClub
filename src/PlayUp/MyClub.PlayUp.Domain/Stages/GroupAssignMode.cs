// -----------------------------------------------------------------------
// <copyright file="GroupAssignMode.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Distinguishes manual group placement from draw apply.
/// </summary>
public enum GroupAssignMode
{
    /// <summary>
    /// Manual placement. The entry must belong to the phase composition, and a target
    /// group that already has an attached match refuses a new member.
    /// </summary>
    Manual,

    /// <summary>
    /// Draw apply. The draw pool is already validated; composition and group-match
    /// checks are not repeated.
    /// </summary>
    Draw,
}
