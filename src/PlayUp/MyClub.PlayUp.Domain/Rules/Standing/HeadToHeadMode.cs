// -----------------------------------------------------------------------
// <copyright file="HeadToHeadMode.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// How head-to-head ranking is applied among teams that remain tied.
/// </summary>
public enum HeadToHeadMode
{
    /// <summary>
    /// Partition the tied group once from the mini-table. Incomplete mini-leagues still apply.
    /// </summary>
    SinglePass = 0,

    /// <summary>
    /// Require every tied pair to have played, then re-apply head-to-head on strictly smaller subgroups.
    /// </summary>
    Recursive = 1
}
