// -----------------------------------------------------------------------
// <copyright file="PlayUpExceptionHandler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Host.Errors;

/// <summary>
/// Maps Domain / Application failures and unreadable requests to minimal ProblemDetails responses.
/// </summary>
/// <param name="logger">Logger for server failures (≥ 500).</param>
internal sealed partial class PlayUpExceptionHandler(ILogger<PlayUpExceptionHandler> logger) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, code) = Map(httpContext, exception);
        if (statusCode is null)
        {
            return false;
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = exception.Message,
            Instance = httpContext.Request.Path
        };
        if (code is not null)
        {
            problem.Extensions["code"] = code;
        }

        switch (exception)
        {
            case ApplicationFailureException { Reasons.Count: > 0 } application:
                {
                    problem.Extensions["reasons"] = application.Reasons;
                    if (application.Code == ApplicationErrorCodes.ReadyConsumerWouldBreak)
                    {
                        problem.Extensions["consumerStageIds"] = application.Reasons;
                    }

                    break;
                }

            case GroupPlacementRejectedException rejected:
                problem.Extensions["entryId"] = rejected.EntryId.Value;
                break;
        }

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            LogServerFailure(logger, exception, code, statusCode.Value, httpContext.Request.Path.Value);
        }

        await ProblemResponseWriter.WriteAsync(httpContext, problem, cancellationToken).ConfigureAwait(false);
        return true;
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Error,
        Message = "Server failure {ErrorCode} returned {StatusCode} for {RequestPath}")]
    private static partial void LogServerFailure(
        ILogger logger,
        Exception exception,
        string? errorCode,
        int statusCode,
        string? requestPath);

    private static (int? StatusCode, string? Title, string? Code) Map(HttpContext httpContext, Exception exception) =>
        exception switch
        {
            ApplicationFailureException application => MapCategory(application.Category, application.Code),
            GroupPlacementRejectedException rejected => MapCategory(rejected.Category, rejected.Code),
            DomainException { Code: { } code } domain when IsNotFoundCode(code) =>
                (StatusCodes.Status404NotFound, "Not found", domain.Code),

            // Stored identifiers are never empty: only a request can supply one.
            DomainException { Code: CommonErrorCodes.IdEmpty } domain =>
                (StatusCodes.Status400BadRequest, "Invalid request", domain.Code),
            DomainException domain =>
                (StatusCodes.Status409Conflict, "Domain rule violation", domain.Code),

            // Carries its own status (400, 413). Handling it keeps a client error out of the unhandled-exception log.
            BadHttpRequestException badRequest =>
                (badRequest.StatusCode, ReasonPhrases.GetReasonPhrase(badRequest.StatusCode), EnumReadCode(httpContext, badRequest)),
            _ => (null, null, null)
        };

    private static string? EnumReadCode(HttpContext httpContext, BadHttpRequestException badRequest)
    {
        if (!RequestEnumErrorMapping.TryFindEnumException(badRequest, out _))
        {
            return null;
        }

        return RequestEnumErrorMapping.FindCode(
            httpContext.Request,
            RequestEnumErrorMapping.FindJsonPath(badRequest));
    }

    private static (int? StatusCode, string? Title, string? Code) MapCategory(
        ApplicationErrorCategory category,
        string code) =>
        category switch
        {
            ApplicationErrorCategory.NotFound => (StatusCodes.Status404NotFound, "Not found", code),
            ApplicationErrorCategory.Conflict => (StatusCodes.Status409Conflict, "Conflict", code),
            ApplicationErrorCategory.Invalid => (StatusCodes.Status400BadRequest, "Invalid request", code),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
        };

    /// <summary>
    /// Whether a Domain code names a missing resource (<c>*NotFound</c>), which maps to 404 rather than 409.
    /// </summary>
    private static bool IsNotFoundCode(string code) =>
        code.EndsWith("NotFound", StringComparison.Ordinal);
}
