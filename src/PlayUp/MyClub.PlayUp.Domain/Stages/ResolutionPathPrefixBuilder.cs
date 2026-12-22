// -----------------------------------------------------------------------
// <copyright file="ResolutionPathPrefixBuilder.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Text;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Shared builders for persisted resolution path prefix segments.
/// </summary>
internal static class ResolutionPathPrefixBuilder
{
    internal static string BuildQualificationSourcePrefix(StageId sourceStageId) =>
        $"Q|{sourceStageId.Value:N}|";

    internal static void AppendQualificationPrefix(StringBuilder sb, StageId sourceStageId, QualificationPath path)
    {
        sb.Append("Q|");
        sb.Append(sourceStageId.Value.ToString("N"));
        sb.Append('|');
        Append(sb, path.Source.Scope?.ToString());
        sb.Append('|');
        Append(sb, path.Source.GroupId?.Value.ToString("N"));
        sb.Append('|');
        Append(sb, path.Source.AcrossGroupsPosition);
        sb.Append('|');
        Append(sb, path.Selection.Mode.ToString());
        sb.Append('|');
        Append(sb, path.Selection.Value);
        sb.Append('|');
        Append(sb, path.Selection.EndValue);
        sb.Append('|');
        Append(sb, path.Condition?.MinimumPoints);
    }

    internal static void AppendProgressionPrefix(StringBuilder sb, StageId sourceStageId, ProgressionPath path)
    {
        sb.Append("P|");
        sb.Append(sourceStageId.Value.ToString("N"));
        sb.Append('|');
        sb.Append(path.SourcePairKey);
        sb.Append('|');
        sb.Append(path.Outcome.ToString());
    }

    private static void Append(StringBuilder sb, string? value) =>
        sb.Append(value ?? "-");

    private static void Append(StringBuilder sb, int? value) =>
        sb.Append(value?.ToString(CultureInfo.InvariantCulture) ?? "-");
}
