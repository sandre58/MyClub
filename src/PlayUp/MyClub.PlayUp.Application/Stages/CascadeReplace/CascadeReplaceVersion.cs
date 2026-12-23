// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceVersion.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages.CascadeReplace;

/// <summary>
/// Fingerprint of every input a cascade or grouped release confirmation is allowed to rewrite against.
/// </summary>
internal static class CascadeReplaceVersion
{
    public static string Compute(
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(drawsByStage);
        ArgumentNullException.ThrowIfNull(penaltiesByStage);

        var builder = new StringBuilder();
        foreach (var stage in stages.OrderBy(stage => stage.Id.Value))
        {
            builder.Append(stage.Id.Value.ToString("N")).Append('|').Append(stage.Status).Append('\n');
            AppendRegulation(builder, stage.Regulation);
            foreach (var round in stage.Rounds.OrderBy(round => round.Id.Value))
            {
                builder.Append("r|").Append(round.Id.Value.ToString("N")).Append('|');
                AppendTieFormat(builder, Stage.ResolveEffectiveTieFormat(round, stage.Regulation));
                builder.Append('\n');
            }

            foreach (var slot in stage.Slots.OrderBy(slot => slot.SlotKey, StringComparer.Ordinal))
            {
                builder.Append("s|").Append(slot.SlotKey).Append('|')
                    .Append(slot.EntryId?.Value.ToString("N") ?? string.Empty);
                AppendProvenance(builder, slot.ResolutionProvenance);
                builder.Append('\n');
            }

            foreach (var group in stage.Groups.OrderBy(group => group.Id.Value))
            {
                builder.Append("g|").Append(group.Id.Value.ToString("N"));
                foreach (var entry in group.EntryIds.OrderBy(entry => entry.Value))
                {
                    builder.Append('|').Append(entry.Value.ToString("N"));
                }

                builder.Append('\n');
            }

            foreach (var entry in stage.CompositionEntries.OrderBy(entry => entry.EntryId.Value))
            {
                builder.Append("p|").Append(entry.EntryId.Value.ToString("N"));
                AppendProvenance(builder, entry.ResolutionProvenance);
                builder.Append('\n');
            }

            foreach (var row in stage.GroupResolutionProvenances.OrderBy(row => row.GroupId.Value)
                         .ThenBy(row => row.EntryId.Value))
            {
                builder.Append("gp|").Append(row.GroupId.Value.ToString("N")).Append('|')
                    .Append(row.EntryId.Value.ToString("N"));
                AppendProvenance(builder, row.Provenance);
                builder.Append('\n');
            }

            foreach (var row in stage.FormPathResolutions.OrderBy(row => row.PathFingerprint, StringComparer.Ordinal))
            {
                builder.Append("f|").Append(row.PathFingerprint).Append('|')
                    .Append(row.EntryId.Value.ToString("N")).Append('\n');
            }

            AppendDraws(builder, DrawsFor(drawsByStage, stage.Id));
            AppendPenalties(builder, PenaltiesFor(penaltiesByStage, stage.Id));
        }

        foreach (var match in matches.OrderBy(match => match.Id.Value))
        {
            builder.Append(match.Id.Value.ToString("N")).Append('|')
                .Append(match.Status).Append('|')
                .Append(match.HomeEntryId?.Value.ToString("N") ?? string.Empty).Append('|')
                .Append(match.AwayEntryId?.Value.ToString("N") ?? string.Empty).Append('|')
                .Append(match.Result?.Type.ToString() ?? string.Empty).Append('|')
                .Append(match.Result?.Score.HomeGoals.ToString(CultureInfo.InvariantCulture) ?? string.Empty)
                .Append('|')
                .Append(match.Result?.Score.AwayGoals.ToString(CultureInfo.InvariantCulture) ?? string.Empty)
                .Append('|')
                .Append(match.Result?.ExtraTimePlayed == true ? '1' : '0').Append('|')
                .Append(match.Result?.PenaltyShootoutScore?.HomeGoals.ToString(CultureInfo.InvariantCulture) ??
                        string.Empty).Append('|')
                .Append(match.Result?.PenaltyShootoutScore?.AwayGoals.ToString(CultureInfo.InvariantCulture) ??
                        string.Empty).Append('|')
                .Append(match.DeclaredParticipations.Count).Append('|')
                .Append(match.RecordedGoals.Count).Append('|')
                .Append(match.RecordedSubstitutions.Count).Append('|')
                .Append(match.RecordedDisciplinaryEvents.Count).Append('\n');
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash);
    }

    private static StageDraws DrawsFor(IReadOnlyDictionary<StageId, StageDraws> drawsByStage, StageId stageId) =>
        drawsByStage.TryGetValue(stageId, out var draws) ? draws : new StageDraws(stageId);

    private static IReadOnlyList<Penalty> PenaltiesFor(
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        StageId stageId) =>
        penaltiesByStage.TryGetValue(stageId, out var penalties) ? penalties.Penalties : [];

    private static void AppendRegulation(StringBuilder builder, StageRegulation regulation)
    {
        var standing = regulation.StandingRules;
        if (standing is null)
        {
            builder.Append("sr|\n");
        }
        else
        {
            builder.Append("sr|")
                .Append(standing.Points.WinPoints.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(standing.Points.DrawPoints.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(standing.Points.LossPoints.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(standing.HeadToHeadMode).Append('|');
            AppendJoined(builder, standing.RankingCriteria.Select(criterion => criterion.ToString()));
            builder.Append('\n');
        }

        builder.Append("tf|");
        AppendTieFormat(builder, Stage.ResolveEffectiveDefault(regulation));
        builder.Append('\n');

        if (regulation.DrawRules is { } drawRules)
        {
            builder.Append("dr|").Append(drawRules.Mode).Append('|')
                .Append(drawRules.SeedingRules?.NumberOfSeeds.ToString(CultureInfo.InvariantCulture) ?? string.Empty)
                .Append('|')
                .Append(drawRules.PotRules?.NumberOfPots.ToString(CultureInfo.InvariantCulture) ?? string.Empty)
                .Append('|');
            var constraints = drawRules.Constraints
                .OrderBy(constraint => constraint.ConstraintType)
                .ThenBy(constraint => constraint.Enforcement)
                .ThenBy(constraint => constraint.MaxPerGroup ?? 0);
            foreach (var constraint in constraints)
            {
                builder.Append(constraint.ConstraintType).Append(':').Append(constraint.Enforcement);
                if (constraint.MaxPerGroup is { } maxPerGroup)
                {
                    builder.Append(':').Append(maxPerGroup.ToString(CultureInfo.InvariantCulture));
                }

                builder.Append(';');
            }

            builder.Append('\n');
        }

        foreach (var path in regulation.QualificationRules?.Paths ?? [])
        {
            AppendQualificationPath(builder, path);
        }

        if (regulation.ProgressionRules is { } progressionRules)
        {
            foreach (var path in progressionRules.Paths.OrderBy(path => path.SourcePairKey, StringComparer.Ordinal))
            {
                AppendProgressionPath(builder, path);
            }
        }

        if (regulation.FinalRankingRules is { } finalRankingRules)
        {
            foreach (var path in finalRankingRules.Paths.OrderBy(path => path.SourcePairKey, StringComparer.Ordinal))
            {
                AppendFinalRankingPath(builder, path);
            }
        }
    }

    private static void AppendQualificationPath(StringBuilder builder, QualificationPath path)
    {
        builder.Append("qp|").Append(path.Order.ToString(CultureInfo.InvariantCulture)).Append('|');
        var source = path.Source;
        builder.Append(source.Scope?.ToString() ?? "Overall").Append('|')
            .Append(source.GroupId?.Value.ToString("N") ?? string.Empty).Append('|')
            .Append(source.AcrossGroupsPosition?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append('|')
            .Append(path.Selection.Mode).Append('|')
            .Append(path.Selection.Value.ToString(CultureInfo.InvariantCulture)).Append('|')
            .Append(path.Selection.EndValue?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append('|');
        if (path.Condition is { } condition)
        {
            builder.Append(condition.MinimumPoints.ToString(CultureInfo.InvariantCulture));
        }

        builder.Append('|');
        AppendPathDestination(builder, path.Destination);
        builder.Append('\n');
    }

    private static void AppendProgressionPath(StringBuilder builder, ProgressionPath path)
    {
        builder.Append("pp|").Append(path.SourcePairKey).Append('|').Append(path.Outcome).Append('|');
        AppendPathDestination(builder, path.Destination);
        builder.Append('\n');
    }

    private static void AppendFinalRankingPath(StringBuilder builder, FinalRankingPath path)
    {
        builder.Append("fp|").Append(path.SourcePairKey).Append('|').Append(path.Outcome).Append('|')
            .Append(path.Rank.ToString(CultureInfo.InvariantCulture)).Append('\n');
    }

    private static void AppendPathDestination(StringBuilder builder, PathDestination destination)
    {
        builder.Append(destination.StageId.Value.ToString("N")).Append('|')
            .Append(destination.Form ? '1' : '0').Append('|')
            .Append(destination.SlotKey ?? string.Empty).Append('|')
            .Append(destination.GroupId?.Value.ToString("N") ?? string.Empty);
    }

    private static void AppendTieFormat(StringBuilder builder, TieFormat? tieFormat)
    {
        if (tieFormat is null)
        {
            builder.Append('-');
            return;
        }

        builder.Append(tieFormat.NumberOfLegs.ToString(CultureInfo.InvariantCulture)).Append('|')
            .Append(tieFormat.AggregateScoring ? '1' : '0').Append('|')
            .Append(tieFormat.AwayGoalsRule is null ? '0' : '1').Append('|')
            .Append(tieFormat.ExtraTimeRule is null ? '0' : '1').Append('|')
            .Append(tieFormat.PenaltyShootoutRule is null ? '0' : '1');
    }

    private static void AppendProvenance(StringBuilder builder, ResolutionProvenance? provenance)
    {
        if (provenance is null)
        {
            builder.Append("||");
            return;
        }

        builder.Append('|').Append(provenance.Kind).Append('|').Append(provenance.SourcePathId).Append('|')
            .Append(provenance.UpstreamResultFingerprint);
    }

    private static void AppendDraws(StringBuilder builder, StageDraws draws)
    {
        foreach (var draw in draws.Draws.OrderBy(draw => draw.Id.Value))
        {
            builder.Append("d|").Append(draw.Id.Value.ToString("N")).Append('|').Append(draw.Kind).Append('|')
                .Append(draw.Status).Append('|').Append(draw.InputsIntent).Append('|').Append(draw.Resolution.State)
                .Append('|');
            if (draw.Inputs is { } inputs)
            {
                AppendJoined(
                    builder,
                    inputs.Entries.OrderBy(entry => entry.Value).Select(entry => entry.Value.ToString("N")));
                builder.Append('|');
            }

            foreach (var placement in draw.Resolution.SlotResults.OrderBy(placement => placement.SlotKey, StringComparer.Ordinal))
            {
                builder.Append(placement.SlotKey).Append(':').Append(placement.EntryId.Value.ToString("N")).Append(';');
            }

            foreach (var placement in draw.Resolution.GroupResults.OrderBy(placement => placement.GroupId.Value))
            {
                builder.Append(placement.GroupId.Value.ToString("N")).Append(':')
                    .Append(placement.EntryId.Value.ToString("N")).Append(';');
            }

            builder.Append('\n');
        }
    }

    private static void AppendPenalties(StringBuilder builder, IReadOnlyList<Penalty> penalties)
    {
        foreach (var penalty in penalties.OrderBy(penalty => penalty.Id.Value))
        {
            builder.Append("pen|").Append(penalty.Id.Value.ToString("N")).Append('|')
                .Append(penalty.EntryId.Value.ToString("N")).Append('|')
                .Append(penalty.PointsDeducted.ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(penalty.Reason ?? string.Empty).Append('\n');
        }
    }

    private static void AppendJoined(StringBuilder builder, IEnumerable<string> values) =>
        builder.AppendJoin(',', values);
}
