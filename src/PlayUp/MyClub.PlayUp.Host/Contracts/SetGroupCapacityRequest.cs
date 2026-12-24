// -----------------------------------------------------------------------
// <copyright file="SetGroupCapacityRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>HTTP body for changing one group's declared capacity.</summary>
/// <param name="Capacity">New capacity (≥ 2).</param>
public sealed record SetGroupCapacityRequest([property: JsonRequired] int Capacity);
