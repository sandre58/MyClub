// -----------------------------------------------------------------------
// <copyright file="RuleKind.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Rule family a destination or intent belongs to. Selects the validation error code and label used when
/// the value is rejected, so shared value objects keep the error reported to users for each family.
/// </summary>
public enum RuleKind
{
    /// <summary>Qualification rules (ranking-based routing).</summary>
    Qualification,

    /// <summary>Progression rules (fixture outcome routing).</summary>
    Progression,
}
