// -----------------------------------------------------------------------
// <copyright file="MediaItemTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Xunit;

namespace MyClub.Media.Domain.Tests;

public sealed class MediaItemTests
{
    [Fact]
    public void Create_WithValidPng_Succeeds()
    {
        var media = MediaItem.Create(MediaContentTypes.Png, 128, "crest.png", DateTimeOffset.UtcNow);

        media.ContentType.Should().Be(MediaContentTypes.Png);
        media.ByteSize.Should().Be(128);
        media.OriginalName.Should().Be("crest.png");
        media.StorageKey.Should().EndWith(".png");
        media.Id.Value.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Create_WithDisallowedContentType_Throws()
    {
        var act = () => MediaItem.Create("image/svg+xml", 128, "x.svg", DateTimeOffset.UtcNow);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(MediaErrorCodes.InvalidContentType);
    }

    [Fact]
    public void Create_WithOversizedPayload_Throws()
    {
        var act = () =>
            MediaItem.Create(MediaContentTypes.Jpeg, MediaPolicies.MaxByteSize + 1, "big.jpg", DateTimeOffset.UtcNow);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(MediaErrorCodes.PayloadTooLarge);
    }

    [Theory]
    [InlineData("a\0b.png", "ab.png")]
    [InlineData("cr\r\nest\t.png", "crest.png")]
    [InlineData("\u007fcrest\u0085.png", "crest.png")]
    [InlineData("\0 crest.png", "crest.png")]
    public void Create_WithControlCharactersInOriginalName_RemovesThem(string originalName, string expected)
    {
        var media = MediaItem.Create(MediaContentTypes.Png, 128, originalName, DateTimeOffset.UtcNow);

        media.OriginalName.Should().Be(expected);
    }

    [Fact]
    public void Create_WithOnlyControlCharactersInOriginalName_StoresNoName()
    {
        var media = MediaItem.Create(MediaContentTypes.Png, 128, "\0\u0001", DateTimeOffset.UtcNow);

        media.OriginalName.Should().BeNull();
    }

    [Fact]
    public void MediaId_Empty_Throws()
    {
        var act = () => new MediaId(Guid.Empty);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(MediaErrorCodes.InvalidMediaId);
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    [InlineData("image/webp")]
    public void IsStorageKey_accepts_the_keys_Create_produces(string contentType)
    {
        var media = MediaItem.Create(contentType, 1, null, DateTimeOffset.UtcNow);

        MediaItem.IsStorageKey(media.StorageKey).Should().BeTrue();
    }

    [Theory]
    [InlineData("notes.txt")]
    [InlineData("photo.png")]
    [InlineData("0123456789abcdef0123456789abcdef")]
    [InlineData("0123456789abcdef0123456789abcdef.gif")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF.png")]
    [InlineData("01234567-89ab-cdef-0123-456789abcdef.png")]
    [InlineData(" 0123456789abcdef0123456789abcdef.png")]
    public void IsStorageKey_rejects_other_file_names(string fileName) =>
        MediaItem.IsStorageKey(fileName).Should().BeFalse();
}
