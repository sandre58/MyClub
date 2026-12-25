// -----------------------------------------------------------------------
// <copyright file="RequestEnumErrorMapping.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using System.Text.RegularExpressions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Host.Hosting;
using MyClub.PlayUp.Host.Serialization;

namespace MyClub.PlayUp.Host.Errors;

/// <summary>
/// Maps a refused request enum to the existing business code of that field, when the field has one.
/// </summary>
internal static partial class RequestEnumErrorMapping
{
    /// <summary>
    /// Finds the business code for an enum refusal on the current request, if the field has one.
    /// </summary>
    /// <param name="request">Current HTTP request.</param>
    /// <param name="jsonPath">JSON path of the refused value, such as <c>$.type</c>.</param>
    /// <returns>The field code, or <see langword="null"/> when the field has none.</returns>
    public static string? FindCode(HttpRequest request, string? jsonPath)
    {
        if (string.IsNullOrWhiteSpace(jsonPath))
        {
            return null;
        }

        var path = ArrayIndexRegex().Replace(jsonPath, "[]");

        // The patterns below describe routes relative to the API root.
        if (!request.Path.StartsWithSegments(ApiRoutes.Prefix, out var relativePath))
        {
            return null;
        }

        var route = relativePath.Value ?? string.Empty;
        foreach (var (method, routePattern, fieldPath, code) in Fields)
        {
            if (HttpMethods.Equals(request.Method, method)
                && routePattern.IsMatch(route)
                && string.Equals(path, fieldPath, StringComparison.Ordinal))
            {
                return code;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="exception"/> or an inner exception is an enum read refusal.
    /// </summary>
    /// <param name="exception">Exception to inspect.</param>
    /// <param name="enumException">The enum refusal when found.</param>
    /// <returns><see langword="true"/> when an enum refusal is present.</returns>
    public static bool TryFindEnumException(Exception exception, out EnumJsonException? enumException)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is EnumJsonException match)
            {
                enumException = match;
                return true;
            }
        }

        enumException = null;
        return false;
    }

    /// <summary>
    /// JSON path carried by the enum refusal, walking inner JSON exceptions when needed.
    /// </summary>
    /// <param name="exception">Exception to inspect.</param>
    /// <returns>The JSON path, or <see langword="null"/>.</returns>
    public static string? FindJsonPath(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is JsonException { Path: { Length: > 0 } path })
            {
                return path;
            }
        }

        return null;
    }

    private static readonly (string Method, Regex Route, string Path, string? Code)[] Fields =
    [
        (HttpMethods.Post, StructureConfigureRegex(), "$.format", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Post, StructureConfigureRegex(), "$.matchGenerationFormat", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Post, CompetitionStagesRegex(), "$.format", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Post, CompetitionStagesRegex(), "$.matchGenerationFormat", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Post, CompetitionStagesInsertRegex(), "$.format", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Post, CompetitionStagesInsertRegex(), "$.matchGenerationFormat", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Post, CompetitionStagesInsertRegex(), "$.position", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Put, StageStructureRegex(), "$.format", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Put, StageStructureRegex(), "$.matchGenerationFormat", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Put, MatchGenerationFormatRegex(), "$.format", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Post, CompleteCompetitionRegex(), "$.mode", ApplicationErrorCodes.InvalidCompletionMode),
        (HttpMethods.Post, StageDrawsRegex(), "$.kind", ApplicationErrorCodes.DrawKindNotSupported),
        (HttpMethods.Post, StageDrawsRegex(), "$.intent", ApplicationErrorCodes.DrawInputsIntentNotSupported),
        (HttpMethods.Post, StageDrawInputsRegex(), "$.intent", ApplicationErrorCodes.DrawInputsIntentNotSupported),
        (HttpMethods.Post, BindToCompetitionRegex(), "$.scope", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Post, MatchFinishRegex(), "$.type", MatchErrorCodes.InvalidResult),
        (HttpMethods.Put, MatchResultRegex(), "$.type", MatchErrorCodes.InvalidResult),
        (HttpMethods.Post, RecordedGoalsRegex(), "$.creditedSide", ApplicationErrorCodes.InvalidSide),
        (HttpMethods.Put, RecordedGoalRegex(), "$.creditedSide", ApplicationErrorCodes.InvalidSide),
        (HttpMethods.Post, RecordedSubstitutionsRegex(), "$.side", ApplicationErrorCodes.InvalidSide),
        (HttpMethods.Put, RecordedSubstitutionRegex(), "$.side", ApplicationErrorCodes.InvalidSide),
        (HttpMethods.Post, DeclaredParticipationsRegex(), "$.side", ApplicationErrorCodes.InvalidSide),
        (HttpMethods.Post, DeclaredParticipationsRegex(), "$.compositionStatus", ApplicationErrorCodes.InvalidCompositionStatus),
        (HttpMethods.Put, CompositionStatusRegex(), "$.compositionStatus", ApplicationErrorCodes.InvalidCompositionStatus),
        (HttpMethods.Post, DeclaredMembersRegex(), "$.role", ApplicationErrorCodes.InvalidDeclaredMemberRole),
        (HttpMethods.Post, DisciplinaryEventsRegex(), "$.type", ApplicationErrorCodes.InvalidDisciplinaryType),
        (HttpMethods.Put, DisciplinaryEventRegex(), "$.type", ApplicationErrorCodes.InvalidDisciplinaryType),
        (HttpMethods.Put, RegulationRegex(), "$.allowedTypes[]", RulesErrorCodes.DisciplinaryRulesInvalid),
        (HttpMethods.Put, RegulationRegex(), "$.rankingCriteria[]", RulesErrorCodes.RankingCriteriaInvalid),
        (HttpMethods.Put, RegulationRegex(), "$.headToHeadMode", RulesErrorCodes.HeadToHeadModeInvalid),
        (HttpMethods.Put, DrawRulesRegex(), "$.mode", RulesErrorCodes.DrawRulesInvalid),
        (HttpMethods.Put, ProgressionRulesRegex(), "$.intents[].outcome", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Put, FinalRankingRulesRegex(), "$.paths[].outcome", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Put, QualificationRulesRegex(), "$.intents[].sourceKind", ApplicationErrorCodes.InvalidStructureIntent),
        (HttpMethods.Put, StandingRulesRegex(), "$.rankingCriteria[]", RulesErrorCodes.RankingCriteriaInvalid),
        (HttpMethods.Put, StandingRulesRegex(), "$.headToHeadMode", RulesErrorCodes.HeadToHeadModeInvalid),
        (HttpMethods.Post, CascadePreviewRegex(), "$.target", null),
        (HttpMethods.Post, CascadeReplaceRegex(), "$.target", null),
        (HttpMethods.Post, ReleasePreviewRegex(), "$.target", null),
        (HttpMethods.Post, ReleaseRegex(), "$.target", null),
        (HttpMethods.Post, ReleaseDefinitiveRegex(), "$.places[].target", null),
        (HttpMethods.Post, ReleaseDefinitiveDeletedRegex(), "$.places[].target", null)
    ];

    [GeneratedRegex(@"\[\d+\]", RegexOptions.CultureInvariant)]
    private static partial Regex ArrayIndexRegex();

    [GeneratedRegex(@"^/competitions/[^/]+/structure$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex StructureConfigureRegex();

    [GeneratedRegex(@"^/competitions/[^/]+/stages$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CompetitionStagesRegex();

    [GeneratedRegex(@"^/competitions/[^/]+/stages/insert$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CompetitionStagesInsertRegex();

    [GeneratedRegex(@"^/stages/[^/]+/structure$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex StageStructureRegex();

    [GeneratedRegex(@"^/stages/[^/]+/match-generation-format$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex MatchGenerationFormatRegex();

    [GeneratedRegex(@"^/competitions/[^/]+/complete$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CompleteCompetitionRegex();

    [GeneratedRegex(@"^/stages/[^/]+/draws$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex StageDrawsRegex();

    [GeneratedRegex(@"^/stages/[^/]+/draws/[^/]+/inputs$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex StageDrawInputsRegex();

    [GeneratedRegex(@"^/stages/[^/]+/bind-to-competition$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex BindToCompetitionRegex();

    [GeneratedRegex(@"^/matches/[^/]+/finish$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex MatchFinishRegex();

    [GeneratedRegex(@"^/matches/[^/]+/result$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex MatchResultRegex();

    [GeneratedRegex(@"^/matches/[^/]+/recorded-goals$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RecordedGoalsRegex();

    [GeneratedRegex(@"^/matches/[^/]+/recorded-goals/[^/]+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RecordedGoalRegex();

    [GeneratedRegex(@"^/matches/[^/]+/recorded-substitutions$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RecordedSubstitutionsRegex();

    [GeneratedRegex(@"^/matches/[^/]+/recorded-substitutions/[^/]+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RecordedSubstitutionRegex();

    [GeneratedRegex(@"^/matches/[^/]+/declared-participations$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DeclaredParticipationsRegex();

    [GeneratedRegex(@"^/matches/[^/]+/declared-participations/[^/]+/composition-status$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CompositionStatusRegex();

    [GeneratedRegex(@"^/competitions/[^/]+/entries/[^/]+/declared-members$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DeclaredMembersRegex();

    [GeneratedRegex(@"^/matches/[^/]+/recorded-disciplinary-events$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DisciplinaryEventsRegex();

    [GeneratedRegex(@"^/matches/[^/]+/recorded-disciplinary-events/[^/]+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DisciplinaryEventRegex();

    [GeneratedRegex(@"^/competitions/[^/]+/regulation$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RegulationRegex();

    [GeneratedRegex(@"^/stages/[^/]+/draw-rules$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DrawRulesRegex();

    [GeneratedRegex(@"^/stages/[^/]+/progression-rules$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ProgressionRulesRegex();

    [GeneratedRegex(@"^/stages/[^/]+/final-ranking-rules$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex FinalRankingRulesRegex();

    [GeneratedRegex(@"^/stages/[^/]+/qualification-rules$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex QualificationRulesRegex();

    [GeneratedRegex(@"^/stages/[^/]+/standing-rules$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex StandingRulesRegex();

    [GeneratedRegex(@"^/stages/[^/]+/resolution/cascade-preview$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CascadePreviewRegex();

    [GeneratedRegex(@"^/stages/[^/]+/resolution/cascade-replace$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CascadeReplaceRegex();

    [GeneratedRegex(@"^/stages/[^/]+/resolution/release-preview$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ReleasePreviewRegex();

    [GeneratedRegex(@"^/stages/[^/]+/resolution/release$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseRegex();

    [GeneratedRegex(@"^/stages/[^/]+/resolution/release-definitive$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseDefinitiveRegex();

    [GeneratedRegex(@"^/stages/[^/]+/resolution/release-definitive-deleted$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseDefinitiveDeletedRegex();
}
