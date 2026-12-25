// -----------------------------------------------------------------------
// <copyright file="MediaUploadEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Application;
using MyClub.Media.Domain;
using MyClub.Media.Infrastructure.Persistence;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class MediaUploadEndpointTests(HostPostgresFixture fixture)
{
    private static readonly byte[] Png1X1 = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static readonly byte[] Jpeg16X16 = Convert.FromBase64String(
        "/9j/4AAQSkZJRgABAgAAAQABAAD//gAQTGF2YzYwLjMxLjEwMgD/2wBDAAgEBAQEBAUFBQUFBQYGBgYGBgYGBgYGBgYHBwcICAgHBwcGBgcHCAgICAkJCQgICAgJCQoKCgwMCwsODg4RERT/xABMAAEBAAAAAAAAAAAAAAAAAAAABgEBAQAAAAAAAAAAAAAAAAAABgcQAQAAAAAAAAAAAAAAAAAAAAARAQAAAAAAAAAAAAAAAAAAAAD/wAARCAAQABADASIAAhEAAxEA/9oADAMBAAIRAxEAPwCLAFF/f//Z");

    private static readonly byte[] Webp16X16 = Convert.FromBase64String(
        "UklGRjwAAABXRUJQVlA4IDAAAADQAQCdASoQABAAAgA0JaACdLoB+AADsAD+8Oj3/yC5YXXI1/8gP+QH/ID/+PIAAAA=");

    [IntegrationFact]
    public async Task Upload_WithNormalizedPngPartTypes_ReturnsCreatedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        foreach (var partType in new[] { "IMAGE/PNG", "image/png; charset=binary" })
        {
            using var response = await UploadAsync(client, Png1X1, partType, "crest.png");
            response.StatusCode.Should().Be(HttpStatusCode.Created, partType);
            var metadata = await response.Content.ReadFromJsonAsync<MediaMetadataDto>(HostJson.Options);
            metadata.Should().NotBeNull();
            metadata.ContentType.Should().Be(MediaContentTypes.Png);
        }
    }

    [IntegrationFact]
    public async Task Upload_ValidPngJpegAndWebp_StoresIdenticalBytesAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        await AssertStoredBytesAsync(client, Png1X1, "image/png", "a.png");
        await AssertStoredBytesAsync(client, Jpeg16X16, "image/jpeg", "a.jpg");
        await AssertStoredBytesAsync(client, Webp16X16, "image/webp", "a.webp");
    }

    [IntegrationFact]
    public async Task Upload_PolyglotPngWithTrailingHtml_IsAcceptedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var payload = Png1X1.Concat([.. "<script>alert(1)</script>"u8]).ToArray();

        using var response = await UploadAsync(client, payload, "image/png", "polyglot.png");
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var metadata = await response.Content.ReadFromJsonAsync<MediaMetadataDto>(HostJson.Options);
        metadata.Should().NotBeNull();

        using var content = await client.GetAsync($"/api/media/{metadata.Id}/content");
        content.StatusCode.Should().Be(HttpStatusCode.OK);
        (await content.Content.ReadAsByteArrayAsync()).Should().Equal(payload);
        AssertNosniff(content);
    }

    [IntegrationFact]
    public async Task Upload_WhenBytesDoNotMatchDeclaredType_ReturnsMismatchAndWritesNothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var filesBefore = CountStoredFiles(factory.MediaStorageRoot);
        var rowsBefore = await CountMediaRowsAsync(factory);

        await AssertMismatchAsync(client, [.. "<html>not-an-image</html>"u8], "image/png", "x.png");
        await AssertMismatchAsync(client, Png1X1, "image/jpeg", "x.jpg");
        await AssertMismatchAsync(client, Jpeg16X16, "image/png", "x.png");
        await AssertMismatchAsync(client, [.. "<html>not-an-image</html>"u8], "IMAGE/PNG", "x.png");

        CountStoredFiles(factory.MediaStorageRoot).Should().Be(filesBefore);
        (await CountMediaRowsAsync(factory)).Should().Be(rowsBefore);
    }

    [IntegrationFact]
    public async Task Upload_WhenFileIsShorterThanTheSignature_ReturnsMismatchAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var filesBefore = CountStoredFiles(factory.MediaStorageRoot);
        var rowsBefore = await CountMediaRowsAsync(factory);

        foreach (var length in new[] { 1, 3, 6, 7 })
        {
            var payload = Png1X1.AsSpan(0, length).ToArray();
            await AssertMismatchAsync(client, payload, "image/png", "short.png");
        }

        var shortWebp = Webp16X16.AsSpan(0, 11).ToArray();
        await AssertMismatchAsync(client, shortWebp, "image/webp", "short.webp");

        CountStoredFiles(factory.MediaStorageRoot).Should().Be(filesBefore);
        (await CountMediaRowsAsync(factory)).Should().Be(rowsBefore);
    }

    [IntegrationFact]
    public async Task Upload_WhenDimensionsAreRefused_ReturnsCodeAndWritesNothingAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var filesBefore = CountStoredFiles(factory.MediaStorageRoot);
        var rowsBefore = await CountMediaRowsAsync(factory);

        // Width field of the IHDR chunk.
        var tooWide = Png1X1.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(tooWide.AsSpan(16), MediaPolicies.MaxImageDimension + 1);
        var headerless = Png1X1.AsSpan(0, 8).ToArray();

        await AssertRefusedAsync(client, tooWide, "image/png", "wide.png", MediaErrorCodes.ImageDimensionsTooLarge);
        await AssertRefusedAsync(client, headerless, "image/png", "empty.png", MediaErrorCodes.ImageDimensionsUnreadable);

        CountStoredFiles(factory.MediaStorageRoot).Should().Be(filesBefore);
        (await CountMediaRowsAsync(factory)).Should().Be(rowsBefore);
    }

    [IntegrationFact]
    public async Task GetContent_SendsNosniff_IncludingMediaInsertedWithoutUploadAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        using var uploaded = await UploadAsync(client, Png1X1, "image/png", "crest.png");
        uploaded.StatusCode.Should().Be(HttpStatusCode.Created);
        var metadata = await uploaded.Content.ReadFromJsonAsync<MediaMetadataDto>(HostJson.Options);
        metadata.Should().NotBeNull();

        using var uploadedContent = await client.GetAsync($"/api/media/{metadata.Id}/content");
        uploadedContent.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertNosniff(uploadedContent);

        var legacyBytes = "<html>legacy-not-an-image</html>"u8.ToArray();
        var legacy = MediaItem.Create(MediaContentTypes.Png, legacyBytes.Length, "legacy.png", DateTimeOffset.UtcNow);
        Directory.CreateDirectory(factory.MediaStorageRoot);
        await File.WriteAllBytesAsync(Path.Combine(factory.MediaStorageRoot, legacy.StorageKey), legacyBytes);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
            db.Set<MediaItem>().Add(legacy);
            await db.SaveChangesAsync();
        }

        using var legacyContent = await client.GetAsync($"/api/media/{legacy.Id.Value}/content");
        legacyContent.StatusCode.Should().Be(HttpStatusCode.OK);
        legacyContent.Content.Headers.ContentType!.MediaType.Should().Be(MediaContentTypes.Png);
        (await legacyContent.Content.ReadAsByteArrayAsync()).Should().Equal(legacyBytes);
        AssertNosniff(legacyContent);
    }

    // The request body limit is enforced by Kestrel, not by the in-memory test server.
    [IntegrationFact]
    public async Task Upload_AroundTheSizeLimit_AcceptsTheMaximumAndRefusesLargerWithOneCodeAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        factory.UseKestrel(0);
        using var client = factory.CreateClient();

        // Lets the server refuse on Content-Length before the body is sent.
        client.DefaultRequestHeaders.ExpectContinue = true;

        using var accepted = await UploadAsync(client, PngOfSize((int)MediaPolicies.MaxByteSize), "image/png", "max.png");
        accepted.StatusCode.Should().Be(HttpStatusCode.Created);

        foreach (var size in new[] { (int)MediaPolicies.MaxByteSize + 1, 25_000_000, 35_000_000 })
        {
            using var refused = await UploadAsync(client, PngOfSize(size), "image/png", "large.png");
            refused.StatusCode.Should().Be(HttpStatusCode.BadRequest, $"{size} bytes");
            using var document = JsonDocument.Parse(await refused.Content.ReadAsStringAsync());
            document.RootElement.GetProperty("code").GetString().Should().Be(MediaErrorCodes.PayloadTooLarge);
        }
    }

    private static byte[] PngOfSize(int size)
    {
        var payload = new byte[size];
        Png1X1.CopyTo(payload, 0);
        return payload;
    }

    private static async Task AssertStoredBytesAsync(
        HttpClient client,
        byte[] payload,
        string contentType,
        string fileName)
    {
        using var response = await UploadAsync(client, payload, contentType, fileName);
        response.StatusCode.Should().Be(HttpStatusCode.Created, contentType);
        var metadata = await response.Content.ReadFromJsonAsync<MediaMetadataDto>(HostJson.Options);
        metadata.Should().NotBeNull();
        metadata.ContentType.Should().Be(contentType);
        metadata.ByteSize.Should().Be(payload.Length);

        using var content = await client.GetAsync($"/api/media/{metadata.Id}/content");
        content.StatusCode.Should().Be(HttpStatusCode.OK);
        content.Content.Headers.ContentLength.Should().Be(payload.Length);
        (await content.Content.ReadAsByteArrayAsync()).Should().Equal(payload);
        AssertNosniff(content);
    }

    private static Task AssertMismatchAsync(
        HttpClient client,
        byte[] payload,
        string contentType,
        string fileName) =>
        AssertRefusedAsync(client, payload, contentType, fileName, MediaErrorCodes.ContentTypeMismatch);

    private static async Task AssertRefusedAsync(
        HttpClient client,
        byte[] payload,
        string contentType,
        string fileName,
        string code)
    {
        using var response = await UploadAsync(client, payload, contentType, fileName);
        var scenario = $"{contentType} ({payload.Length} bytes)";
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, scenario);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json", scenario);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("code").GetString().Should().Be(code, scenario);
    }

    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client,
        byte[] payload,
        string contentType,
        string fileName)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(payload);
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(fileContent, "file", fileName);
        return await client.PostAsync("/api/media", form);
    }

    private static void AssertNosniff(HttpResponseMessage response)
    {
        response.Headers.TryGetValues("X-Content-Type-Options", out var values).Should().BeTrue();
        values!.Single().Should().Be("nosniff");
    }

    private static int CountStoredFiles(string storageRoot) =>
        Directory.Exists(storageRoot) ? Directory.GetFiles(storageRoot).Length : 0;

    private static async Task<int> CountMediaRowsAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        return await db.Set<MediaItem>().CountAsync();
    }
}
