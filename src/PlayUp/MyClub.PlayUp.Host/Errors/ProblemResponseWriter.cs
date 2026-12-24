// -----------------------------------------------------------------------
// <copyright file="ProblemResponseWriter.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MyClub.PlayUp.Host.Correlation;
using MyClub.PlayUp.Host.Serialization;

namespace MyClub.PlayUp.Host.Errors;

/// <summary>
/// Writes every error response, whether it comes from an exception handler or from the framework.
/// </summary>
/// <remarks>
/// The request <c>Accept</c> header is ignored: the framework's own writer leaves the body empty
/// when the client does not accept JSON, as with an image request.
/// </remarks>
internal sealed class ProblemResponseWriter : IProblemDetailsWriter
{
    /// <summary>
    /// Writes <paramref name="problem"/> as <c>application/problem+json</c> with the request correlation id.
    /// </summary>
    /// <param name="httpContext">HTTP context whose response receives the body.</param>
    /// <param name="problem">Problem to write; a missing status or title is filled from the response.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the body is written.</returns>
    public static Task WriteAsync(
        HttpContext httpContext,
        ProblemDetails problem,
        CancellationToken cancellationToken = default)
    {
        var statusCode = problem.Status ?? httpContext.Response.StatusCode;
        problem.Status = statusCode;
        problem.Title ??= ReasonPhrases.GetReasonPhrase(statusCode);
        problem.Extensions["correlationId"] = httpContext.GetCorrelationId();
        httpContext.Response.StatusCode = statusCode;
        return httpContext.Response.WriteAsJsonAsync(
            problem,
            problem.GetType(),
            options: null,
            contentType: "application/problem+json",
            cancellationToken);
    }

    /// <inheritdoc />
    public bool CanWrite(ProblemDetailsContext context) => true;

    /// <inheritdoc />
    public ValueTask WriteAsync(ProblemDetailsContext context)
    {
        TryAddEnumReadCode(context);
        return new(WriteAsync(context.HttpContext, context.ProblemDetails));
    }

    private static void TryAddEnumReadCode(ProblemDetailsContext context)
    {
        if (context.ProblemDetails.Extensions.ContainsKey("code")
            || context.ProblemDetails is not HttpValidationProblemDetails validation)
        {
            return;
        }

        foreach (var (path, messages) in validation.Errors)
        {
            if (!messages.Any(message =>
                    message.Contains(EnumJsonException.MessagePrefix, StringComparison.Ordinal)))
            {
                continue;
            }

            var code = RequestEnumErrorMapping.FindCode(context.HttpContext.Request, path);
            if (code is not null)
            {
                context.ProblemDetails.Extensions["code"] = code;
                return;
            }
        }
    }
}
