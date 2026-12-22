// -----------------------------------------------------------------------
// <copyright file="SampleRegulations.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.TestKit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Compatibility shim — prefer <see cref="RegulationPacks"/> in new Host seeds.
/// </summary>
internal static class SampleRegulations
{
    public static Regulation Standard() => RegulationPacks.Standard();

    public static Regulation WithHeadToHeadMode(HeadToHeadMode headToHeadMode)
    {
        var standard = Standard();
        return new Regulation(
            standard.EntryRules,
            standard.MatchRules,
            new StandingRules(
                standard.StandingRules.Points,
                standard.StandingRules.RankingCriteria,
                headToHeadMode),
            standard.DisciplinaryRules);
    }

    public static TieFormat KnockoutTieDecidable() =>
        new(
            TieFormat.SingleLeg,
            aggregateScoring: false,
            penaltyShootoutRule: new PenaltyShootoutRule());
}
