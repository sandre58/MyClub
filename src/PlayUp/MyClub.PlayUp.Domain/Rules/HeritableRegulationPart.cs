// -----------------------------------------------------------------------
// <copyright file="HeritableRegulationPart.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Sub-VO grain that can follow Competition defaults on a Stage (<c>DefaultsBinding</c>).
/// </summary>
[Flags]
public enum HeritableRegulationPart
{
    /// <summary>No regulation parts bound to competition defaults.</summary>
    None = 0,

    /// <summary>MatchRules.Duration.</summary>
    MatchDuration = 1 << 0,

    /// <summary>MatchRules.ExtraTimePolicy (presence + values).</summary>
    ExtraTime = 1 << 1,

    /// <summary>MatchRules.PenaltyShootoutPolicy (presence + values).</summary>
    PenaltyShootout = 1 << 2,

    /// <summary>MatchRules.AdministrativeResultPolicy.</summary>
    AdministrativeResult = 1 << 3,

    /// <summary>StandingRules.Points.</summary>
    Points = 1 << 4,

    /// <summary>StandingRules.RankingCriteria and StandingRules.HeadToHeadMode.</summary>
    RankingCriteria = 1 << 5
}
