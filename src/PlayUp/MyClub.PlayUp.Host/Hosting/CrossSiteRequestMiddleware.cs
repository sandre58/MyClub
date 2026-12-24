// -----------------------------------------------------------------------
// <copyright file="CrossSiteRequestMiddleware.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using MyClub.PlayUp.Host.Errors;

namespace MyClub.PlayUp.Host.Hosting;

/// <summary>
/// Refuses state-changing requests that the browser marks as <c>cross-site</c>.
/// </summary>
internal sealed class CrossSiteRequestMiddleware(RequestDelegate next)
{
    private const string SecFetchSiteHeaderName = "Sec-Fetch-Site";
    private const string CrossSite = "cross-site";

    /// <summary>
    /// Invokes the middleware.
    /// </summary>
    /// <param name="context">HTTP context.</param>
    /// <returns>A task that completes when the pipeline finishes.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (IsStateChanging(context.Request.Method) && IsCrossSite(context.Request))
        {
            await ProblemResponseWriter.WriteAsync(
                    context,
                    new ProblemDetails { Status = StatusCodes.Status403Forbidden },
                    context.RequestAborted)
                .ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    }

    private static bool IsStateChanging(string method) =>
        HttpMethods.IsPost(method)
        || HttpMethods.IsPut(method)
        || HttpMethods.IsPatch(method)
        || HttpMethods.IsDelete(method);

    private static bool IsCrossSite(HttpRequest request) =>
        string.Equals(
            request.Headers[SecFetchSiteHeaderName].ToString(),
            CrossSite,
            StringComparison.OrdinalIgnoreCase);
}
