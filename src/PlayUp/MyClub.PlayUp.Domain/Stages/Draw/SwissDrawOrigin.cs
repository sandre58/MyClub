// -----------------------------------------------------------------------
// <copyright file="SwissDrawOrigin.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// How a Swiss round 1 draw resolution was produced.
/// </summary>
public enum SwissDrawOrigin
{
    /// <summary>
    /// Random shuffle with recorded seed.
    /// </summary>
    Random = 0,

    /// <summary>
    /// Manual case-by-case placement.
    /// </summary>
    Manual = 1
}
