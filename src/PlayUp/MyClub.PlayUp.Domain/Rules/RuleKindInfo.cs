// -----------------------------------------------------------------------
// <copyright file="RuleKindInfo.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Maps a <see cref="RuleKind"/> to its error code and label.
/// </summary>
internal static class RuleKindInfo
{
    /// <summary>Returns the rules error code reported for invalid values of the given kind.</summary>
    /// <param name="kind">The rule family.</param>
    /// <returns>The error code.</returns>
    internal static string ErrorCode(RuleKind kind) => kind switch
    {
        RuleKind.Qualification => RulesErrorCodes.QualificationRulesInvalid,
        RuleKind.Progression => RulesErrorCodes.ProgressionRulesInvalid,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>Returns the human-readable label used in validation messages for the given kind.</summary>
    /// <param name="kind">The rule family.</param>
    /// <returns>The label.</returns>
    internal static string Label(RuleKind kind) => kind switch
    {
        RuleKind.Qualification => "Qualification",
        RuleKind.Progression => "Progression",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
