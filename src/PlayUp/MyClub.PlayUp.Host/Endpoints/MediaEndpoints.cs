// -----------------------------------------------------------------------
// <copyright file="MediaEndpoints.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using MyClub.Media.Application.Media;
using MyClub.Media.Domain;
using MyClub.PlayUp.Host.Contracts;

namespace MyClub.PlayUp.Host.Endpoints;

internal static class MediaEndpoints
{
    // The request body also carries the multipart boundaries and part headers.
    private const long MultipartEnvelopeAllowance = 64 * 1024;

    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(
            "/media",
            async (HttpRequest request, MediaService mediaService, CancellationToken cancellationToken) =>
            {
                if (!request.HasFormContentType)
                {
                    throw new BadHttpRequestException("Expected multipart/form-data with a 'file' field.");
                }

                var form = await ReadUploadFormAsync(request, cancellationToken);
                var file = form.Files.GetFile("file");
                if (file is null || file.Length == 0)
                {
                    throw new BadHttpRequestException("A non-empty 'file' form field is required.");
                }

                await using var stream = file.OpenReadStream();
                var metadata = await mediaService
                    .CreateAsync(stream, file.ContentType, file.Length, file.FileName, cancellationToken);

                return Results.Created(
                    $"/media/{metadata.Id}",
                    new MediaMetadataResponse(
                        metadata.Id,
                        metadata.ContentType,
                        metadata.ByteSize,
                        metadata.OriginalName,
                        metadata.CreatedAt));
            })
            .WithMetadata(new RequestSizeLimitAttribute(MediaPolicies.MaxByteSize + MultipartEnvelopeAllowance));

        app.MapGet(
            "/media/{mediaId:guid}",
            async (Guid mediaId, MediaService mediaService, CancellationToken cancellationToken) =>
            {
                var metadata = await mediaService
                    .GetMetadataAsync(new MediaId(mediaId), cancellationToken);

                return Results.Ok(
                    new MediaMetadataResponse(
                        metadata.Id,
                        metadata.ContentType,
                        metadata.ByteSize,
                        metadata.OriginalName,
                        metadata.CreatedAt));
            });

        app.MapGet(
            "/media/{mediaId:guid}/content",
            async (
                Guid mediaId,
                MediaService mediaService,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
            {
                var content = await mediaService
                    .OpenContentAsync(new MediaId(mediaId), cancellationToken);

                httpContext.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                httpContext.Response.Headers.XContentTypeOptions = "nosniff";
                httpContext.Response.ContentLength = content.ByteSize;

                return Results.File(
                    content.Content,
                    content.ContentType,
                    enableRangeProcessing: false);
            });

        return app;
    }

    private static async Task<IFormCollection> ReadUploadFormAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await request.ReadFormAsync(cancellationToken);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            // Same refusal as a file that is read and then measured, so clients get one code.
            throw new DomainException(
                $"Media payload exceeds the maximum of {MediaPolicies.MaxByteSize} bytes.",
                MediaErrorCodes.PayloadTooLarge,
                exception);
        }
        catch (Exception exception) when (IsMalformedBody(exception))
        {
            throw new BadHttpRequestException("The multipart body could not be read.", exception);
        }
    }

    // The form reader reports a truncated body as a plain IOException with the default HResult. A server
    // failure while buffering the file (disk full, missing temp directory) carries another type or HResult
    // and must stay a logged 500.
    private static bool IsMalformedBody(Exception exception) =>
        exception is InvalidDataException
        || (exception.GetType() == typeof(IOException) && exception.HResult == new IOException().HResult);
}
