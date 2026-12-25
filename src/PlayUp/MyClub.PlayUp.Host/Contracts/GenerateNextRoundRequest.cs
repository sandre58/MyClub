// -----------------------------------------------------------------------
// <copyright file="GenerateNextRoundRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// Optional body for <c>POST /api/stages/{stageId}/swiss/generate-next-round</c>.
/// </summary>
/// <param name="PreviewFingerprint">When set, generation fails closed if the preview changed.</param>
public sealed record GenerateNextRoundRequest(string? PreviewFingerprint = null);
