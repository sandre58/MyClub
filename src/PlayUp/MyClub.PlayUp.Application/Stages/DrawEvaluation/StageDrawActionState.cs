// -----------------------------------------------------------------------
// <copyright file="StageDrawActionState.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Whether a projected draw action is offered.
/// </summary>
public enum StageDrawActionState
{
    /// <summary>The action is not offered.</summary>
    Hidden,

    /// <summary>The action is offered. Success is not guaranteed.</summary>
    Available,

    /// <summary>The action is offered and disabled. <c>blockCode</c> explains why.</summary>
    Blocked
}
