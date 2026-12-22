// -----------------------------------------------------------------------
// <copyright file="StageTransition.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Lifecycle command applied to a <see cref="Stage"/>.
/// Allowed sources, the target status, and the refusal code live in <see cref="StageLifecycleTransitions"/>.
/// </summary>
public enum StageTransition
{
    /// <summary>Draft to Ready.</summary>
    Prepare = 0,

    /// <summary>Ready to Running.</summary>
    Start = 1,

    /// <summary>Running to Suspended.</summary>
    Suspend = 2,

    /// <summary>Suspended to Running.</summary>
    Resume = 3,

    /// <summary>Running or Suspended to Completed.</summary>
    Complete = 4,

    /// <summary>Ready to Draft.</summary>
    RevertToDraft = 5,

    /// <summary>Running or Suspended to Ready.</summary>
    RevertToReady = 6,
}
