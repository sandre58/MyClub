// -----------------------------------------------------------------------
// <copyright file="ExpectedShootoutRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// A penalty shootout score as the caller last saw it.
/// </summary>
/// <param name="HomeGoals">Home kicks scored.</param>
/// <param name="AwayGoals">Away kicks scored.</param>
public sealed record ExpectedShootoutRequest(
    [property: JsonRequired] int HomeGoals,
    [property: JsonRequired] int AwayGoals);
