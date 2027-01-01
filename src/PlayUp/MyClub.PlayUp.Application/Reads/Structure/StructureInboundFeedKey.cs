// -----------------------------------------------------------------------
// <copyright file="StructureInboundFeedKey.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Stable wire key of one inbound feed rule.
/// </summary>
internal static class StructureInboundFeedKey
{
    internal static string Qualification(StageId sourceStageId, QualificationPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return $"q-{sourceStageId.Value}-{path.Order}";
    }

    internal static string Progression(StageId sourceStageId, ProgressionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return $"p-{sourceStageId.Value}-{path.SourcePairKey}-{path.Outcome}";
    }
}
