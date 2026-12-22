// -----------------------------------------------------------------------
// <copyright file="Stage.Draws.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Writes the draw rules. Callers go through <see cref="StageDrawService.ReplaceDrawRules"/>, which guards
    /// the change against the stage draws.
    /// </summary>
    internal void SetDrawRules(DrawRules? drawRules, IClock clock)
    {
        EnsureStructureMutable();
        Regulation = Regulation.WithDrawRules(drawRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }
}
