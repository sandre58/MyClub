// -----------------------------------------------------------------------
// <copyright file="WebClient.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Serilog;

namespace MyClub.PlayUp.Host.Hosting;

/// <summary>
/// Serves the production build of the web client from the web root, when it holds one.
/// </summary>
internal static class WebClient
{
    private const string IndexFile = "index.html";
    private const string HealthPrefix = "/health";

    // Vite puts a content hash in the name of every file under this folder.
    private const string HashedAssetsPrefix = "/assets";

    /// <summary>
    /// Registers the compression used for the built assets of the web client.
    /// </summary>
    /// <param name="services">Services being configured.</param>
    internal static void AddWebClientCompression(this IServiceCollection services) =>
        // Also over HTTPS: only public build files are compressed, so no secret can be guessed from a size.
        services.AddResponseCompression(static options => options.EnableForHttps = true);

    /// <summary>
    /// Adds the web client to the pipeline. Without <c>index.html</c> the pipeline is left unchanged.
    /// </summary>
    /// <param name="app">Application being configured.</param>
    internal static void UseWebClient(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!app.Environment.WebRootFileProvider.GetFileInfo(IndexFile).Exists)
        {
            // In development the Vite server serves the client.
            if (!app.Environment.IsDevelopment())
            {
                Log.Warning(
                    "No web client in {WebRoot}: the Host serves the API only",
                    app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"));
            }

            return;
        }

        // Routing runs first so that the rewrite and the static files only see unmatched requests.
        app.UseRouting();
        app.Use(ServeIndexForClientRoutesAsync);
        app.UseWhen(
            static context => context.Request.Path.StartsWithSegments(HashedAssetsPrefix, StringComparison.OrdinalIgnoreCase),
            static assets => assets.UseResponseCompression());
        app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = SetCacheHeaders });
    }

    private static async Task ServeIndexForClientRoutesAsync(HttpContext context, RequestDelegate next)
    {
        var path = context.Request.Path;
        if (!IsClientRoute(context))
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        context.Request.Path = "/" + IndexFile;
        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            // The request log keeps the path that was asked for.
            context.Request.Path = path;
        }
    }

    // A path with an extension names a file: a missing one stays a 404 instead of returning the page.
    private static bool IsClientRoute(HttpContext context) =>
        context.GetEndpoint() is null
        && (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
        && !context.Request.Path.StartsWithSegments(ApiRoutes.Prefix, StringComparison.OrdinalIgnoreCase)
        && !context.Request.Path.StartsWithSegments(HealthPrefix, StringComparison.OrdinalIgnoreCase)
        && !Path.HasExtension(context.Request.Path.Value);

    // Only a hashed name changes with its content: every other file, the page first, is revalidated.
    private static void SetCacheHeaders(StaticFileResponseContext response) =>
        response.Context.Response.Headers.CacheControl =
            response.Context.Request.Path.StartsWithSegments(HashedAssetsPrefix, StringComparison.OrdinalIgnoreCase)
                ? "public, max-age=31536000, immutable"
                : "no-cache";
}
