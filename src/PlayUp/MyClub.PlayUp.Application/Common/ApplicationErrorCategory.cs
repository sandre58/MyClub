// -----------------------------------------------------------------------
// <copyright file="ApplicationErrorCategory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application;

/// <summary>
/// Why an application failure refuses a request.
/// </summary>
public enum ApplicationErrorCategory
{
    /// <summary>
    /// The request is wrong whatever the current state.
    /// </summary>
    Invalid,

    /// <summary>
    /// The targeted resource does not exist.
    /// </summary>
    NotFound,

    /// <summary>
    /// The request is well formed and the current state refuses it.
    /// </summary>
    Conflict
}
