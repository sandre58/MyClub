// -----------------------------------------------------------------------
// <copyright file="ProblemResponseWriter.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MyClub.PlayUp.Host.Correlation;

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
    public ValueTask WriteAsync(ProblemDetailsContext context) =>
        new(WriteAsync(context.HttpContext, context.ProblemDetails));
}
