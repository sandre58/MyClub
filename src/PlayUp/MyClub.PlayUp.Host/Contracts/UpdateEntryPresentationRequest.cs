// -----------------------------------------------------------------------
// <copyright file="UpdateEntryPresentationRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for updating entry presentation (null clears logo/colors; short name required).
/// </summary>
/// <param name="ShortName">Required short name.</param>
/// <param name="LogoMediaId">Logo Media Guid, or null to clear.</param>
/// <param name="PrimaryColor">Primary color, or null to clear.</param>
/// <param name="SecondaryColor">Secondary color, or null to clear.</param>
/// <param name="ExpectedVersion">Opaque <c>presentationVersion</c> the change is based on.</param>
public sealed record UpdateEntryPresentationRequest(
    [property: JsonRequired] string? ShortName,
    [property: JsonRequired] Guid? LogoMediaId,
    [property: JsonRequired] string? PrimaryColor,
    [property: JsonRequired] string? SecondaryColor,
    [property: JsonRequired] string ExpectedVersion);
