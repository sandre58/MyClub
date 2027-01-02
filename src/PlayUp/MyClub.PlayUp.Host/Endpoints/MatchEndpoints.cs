// -----------------------------------------------------------------------
// <copyright file="MatchEndpoints.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Matches;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Host.Contracts;

namespace MyClub.PlayUp.Host.Endpoints;

internal static class MatchEndpoints
{
    public static IEndpointRouteBuilder MapMatchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(
            "/matches/{matchId:guid}",
            async (Guid matchId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                var detail = await executor
                    .GetMatchDetailAsync(new MatchId(matchId), cancellationToken);
                return Results.Ok(detail);
            });

        app.MapPost(
            "/matches/{matchId:guid}/start",
            async (Guid matchId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor.StartMatchAsync(new MatchId(matchId), cancellationToken);
                return Results.NoContent();
            });

        app.MapPost(
            "/matches/{matchId:guid}/finish",
            async (
                Guid matchId,
                FinishMatchRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var entry = ToEntry(request);
                var expectedRunningScore = ToRunningScore(request.ExpectedRunningScore);
                await executor
                    .FinishMatchFromEntryAsync(new MatchId(matchId), entry, expectedRunningScore, cancellationToken);
                return Results.NoContent();
            });

        app.MapPut(
            "/matches/{matchId:guid}/result",
            async (
                Guid matchId,
                CorrectMatchResultRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                var entry = ToEntry(request);
                var expectedResult = ToExpectation(request.ExpectedResult);
                await executor
                    .CorrectMatchResultFromEntryAsync(new MatchId(matchId), entry, expectedResult, cancellationToken);
                return Results.NoContent();
            });

        app.MapPost(
            "/matches/{matchId:guid}/declared-participations",
            async (
                Guid matchId,
                AddDeclaredParticipationRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .AddDeclaredParticipationAsync(
                        new MatchId(matchId),
                        new MemberId(request.MemberId),
                        request.Side,
                        request.CompositionStatus,
                        request.JerseyNumber,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapDelete(
            "/matches/{matchId:guid}/declared-participations/{memberId:guid}",
            async (Guid matchId, Guid memberId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor
                    .RemoveDeclaredParticipationAsync(new MatchId(matchId), new MemberId(memberId), cancellationToken);
                return Results.NoContent();
            });

        app.MapPut(
            "/matches/{matchId:guid}/declared-participations/{memberId:guid}/composition-status",
            async (
                Guid matchId,
                Guid memberId,
                ChangeDeclaredParticipationCompositionStatusRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .ChangeDeclaredParticipationCompositionStatusAsync(
                        new MatchId(matchId),
                        new MemberId(memberId),
                        request.CompositionStatus,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapPut(
            "/matches/{matchId:guid}/declared-participations/{memberId:guid}/jersey-number",
            async (
                Guid matchId,
                Guid memberId,
                SetDeclaredParticipationJerseyNumberRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .SetDeclaredParticipationJerseyNumberAsync(
                        new MatchId(matchId),
                        new MemberId(memberId),
                        request.JerseyNumber,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapPut(
            "/matches/{matchId:guid}/running-score",
            async (
                Guid matchId,
                SetRunningScoreRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                // Negative goals are refused before the match is read.
                RequestedRuleValue.Build(() => new RunningScore(request.HomeGoals, request.AwayGoals));
                var expected = request.ExpectedRunningScore;
                var expectedRunningScore =
                    RequestedRuleValue.Build(() => new RunningScore(expected.HomeGoals, expected.AwayGoals));
                await executor
                    .SetRunningScoreAsync(
                        new MatchId(matchId),
                        request.HomeGoals,
                        request.AwayGoals,
                        expectedRunningScore,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapPost(
            "/matches/{matchId:guid}/recorded-goals",
            async (
                Guid matchId,
                RecordGoalRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .RecordGoalAsync(
                        new MatchId(matchId),
                        new MemberId(request.ScorerMemberId),
                        request.CreditedSide,
                        request.AssisterMemberId is { } assister ? new MemberId(assister) : null,
                        [.. request.KnownGoalIds.Select(goalId => new GoalId(goalId))],
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapPut(
            "/matches/{matchId:guid}/recorded-goals/{goalId:guid}",
            async (
                Guid matchId,
                Guid goalId,
                CorrectRecordedGoalRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .CorrectRecordedGoalAsync(
                        new MatchId(matchId),
                        new GoalId(goalId),
                        new MemberId(request.ScorerMemberId),
                        request.CreditedSide,
                        request.AssisterMemberId is { } assister ? new MemberId(assister) : null,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapDelete(
            "/matches/{matchId:guid}/recorded-goals/{goalId:guid}",
            async (Guid matchId, Guid goalId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor
                    .RemoveRecordedGoalAsync(new MatchId(matchId), new GoalId(goalId), cancellationToken);
                return Results.NoContent();
            });

        app.MapPost(
            "/matches/{matchId:guid}/recorded-substitutions",
            async (
                Guid matchId,
                RecordSubstitutionRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .RecordSubstitutionAsync(
                        new MatchId(matchId),
                        new MemberId(request.OutMemberId),
                        new MemberId(request.InMemberId),
                        request.Side,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapPut(
            "/matches/{matchId:guid}/recorded-substitutions/{substitutionId:guid}",
            async (
                Guid matchId,
                Guid substitutionId,
                RecordSubstitutionRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .CorrectRecordedSubstitutionAsync(
                        new MatchId(matchId),
                        new SubstitutionId(substitutionId),
                        new MemberId(request.OutMemberId),
                        new MemberId(request.InMemberId),
                        request.Side,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapDelete(
            "/matches/{matchId:guid}/recorded-substitutions/{substitutionId:guid}",
            async (Guid matchId, Guid substitutionId, UseCaseExecutor executor, CancellationToken cancellationToken) =>
            {
                await executor
                    .RemoveRecordedSubstitutionAsync(
                        new MatchId(matchId),
                        new SubstitutionId(substitutionId),
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapPost(
            "/matches/{matchId:guid}/recorded-disciplinary-events",
            async (
                Guid matchId,
                RecordDisciplinaryEventRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .RecordDisciplinaryEventAsync(
                        new MatchId(matchId),
                        new MemberId(request.MemberId),
                        request.Type,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapPut(
            "/matches/{matchId:guid}/recorded-disciplinary-events/{disciplinaryEventId:guid}",
            async (
                Guid matchId,
                Guid disciplinaryEventId,
                RecordDisciplinaryEventRequest request,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .CorrectRecordedDisciplinaryEventAsync(
                        new MatchId(matchId),
                        new DisciplinaryEventId(disciplinaryEventId),
                        new MemberId(request.MemberId),
                        request.Type,
                        cancellationToken);
                return Results.NoContent();
            });

        app.MapDelete(
            "/matches/{matchId:guid}/recorded-disciplinary-events/{disciplinaryEventId:guid}",
            async (
                Guid matchId,
                Guid disciplinaryEventId,
                UseCaseExecutor executor,
                CancellationToken cancellationToken) =>
            {
                await executor
                    .RemoveRecordedDisciplinaryEventAsync(
                        new MatchId(matchId),
                        new DisciplinaryEventId(disciplinaryEventId),
                        cancellationToken);
                return Results.NoContent();
            });

        return app;
    }

    private static RunningScore? ToRunningScore(RunningScoreRequest? request) =>
        request is null
            ? null
            : RequestedRuleValue.Build(() => new RunningScore(request.HomeGoals, request.AwayGoals));

    private static MatchResultEntry ToEntry(FinishMatchRequest request) =>
        new MatchResultEntry(
            request.Type,
            request.HomeGoals,
            request.AwayGoals,
            request.ExtraTimePlayed,
            request.PenaltyShootoutHomeGoals,
            request.PenaltyShootoutAwayGoals).EnsureWellFormed();

    private static MatchResultEntry ToEntry(CorrectMatchResultRequest request) =>
        new MatchResultEntry(
            request.Type,
            request.HomeGoals,
            request.AwayGoals,
            request.ExtraTimePlayed,
            request.PenaltyShootoutHomeGoals,
            request.PenaltyShootoutAwayGoals).EnsureWellFormed();

    private static MatchResultExpectation ToExpectation(ExpectedMatchResultRequest request) =>
        new(
            request.Type,
            request.HomeGoals,
            request.AwayGoals,
            request.ExtraTimePlayed,
            request.Shootout?.HomeGoals,
            request.Shootout?.AwayGoals,
            request.HomeEntryId,
            request.AwayEntryId);
}
