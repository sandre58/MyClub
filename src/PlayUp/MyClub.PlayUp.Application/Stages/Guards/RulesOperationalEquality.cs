// -----------------------------------------------------------------------
// <copyright file="RulesOperationalEquality.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Feed/exit gates compare path projections only: path-list rebuilds mint new intent ids while paths stay the same.
/// </summary>
internal static class RulesOperationalEquality
{
    internal static bool SameQualificationPaths(QualificationRules? left, QualificationRules? right) =>
        (left is null && right is null)
        || (left is not null && right is not null && left.Paths.SequenceEqual(right.Paths));

    internal static bool SameProgressionPaths(ProgressionRules? left, ProgressionRules? right) =>
        (left is null && right is null)
        || (left is not null && right is not null && left.Paths.SequenceEqual(right.Paths));
}
