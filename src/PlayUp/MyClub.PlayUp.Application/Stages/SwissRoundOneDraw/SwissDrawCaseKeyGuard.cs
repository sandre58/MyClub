// -----------------------------------------------------------------------
// <copyright file="SwissDrawCaseKeyGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Validates Swiss case keys against the photographed entry pool before mutating a draw.
/// </summary>
internal static class SwissDrawCaseKeyGuard
{
    internal static void EnsureKnownForDraw(Draw draw, string caseKey)
    {
        ArgumentNullException.ThrowIfNull(draw);

        SwissDrawCaseKey parsed;
        try
        {
            parsed = SwissDrawCaseKey.Parse(caseKey);
        }
        catch (DomainException exception) when (exception.Code == StageErrorCodes.SwissDrawPairingInvalid)
        {
            throw new DomainException(
                $"Swiss draw case '{caseKey}' is unknown.",
                StageErrorCodes.SwissDrawCaseKeyUnknown);
        }

        if (draw.Inputs is null)
        {
            throw new ApplicationFailureException(
                $"Draw '{draw.Id}' requires configured inputs before Swiss case edits.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        var allowed = SwissDrawCaseKey.EnumerateForEntryCount(draw.Inputs.Entries.Count)
            .Select(key => key.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!allowed.Contains(parsed.Value))
        {
            throw new DomainException(
                $"Swiss draw case '{caseKey}' is unknown.",
                StageErrorCodes.SwissDrawCaseKeyUnknown);
        }
    }
}
