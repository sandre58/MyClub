// -----------------------------------------------------------------------
// <copyright file="MediaContentSignatureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.Media.Domain;
using Xunit;

namespace MyClub.Media.Domain.Tests;

public sealed class MediaContentSignatureTests
{
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0];
    private static readonly byte[] WebpHeader =
    [
        (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0x00, 0x00, 0x00, 0x00, (byte)'W', (byte)'E', (byte)'B', (byte)'P'
    ];

    [Fact]
    public void Matches_WithPngSignature_ReturnsTrue()
    {
        MediaContentSignature.Matches(MediaContentTypes.Png, PngHeader).Should().BeTrue();
    }

    [Fact]
    public void Matches_WithJpegSignature_ReturnsTrue()
    {
        MediaContentSignature.Matches(MediaContentTypes.Jpeg, JpegHeader).Should().BeTrue();
    }

    [Fact]
    public void Matches_WithWebpSignature_ReturnsTrue()
    {
        MediaContentSignature.Matches(MediaContentTypes.Webp, WebpHeader).Should().BeTrue();
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    [InlineData("image/webp")]
    public void Matches_WithHtml_ReturnsFalse(string contentType)
    {
        MediaContentSignature.Matches(contentType, "<html></html>"u8).Should().BeFalse();
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    [InlineData("image/webp")]
    public void Matches_WithSvg_ReturnsFalse(string contentType)
    {
        MediaContentSignature.Matches(contentType, "<svg xmlns='http://www.w3.org/2000/svg'></svg>"u8)
            .Should()
            .BeFalse();
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    [InlineData("image/webp")]
    public void Matches_WithPlainText_ReturnsFalse(string contentType)
    {
        MediaContentSignature.Matches(contentType, "not-an-image"u8).Should().BeFalse();
    }

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    [InlineData("image/webp")]
    public void Matches_WithEmptyHeader_ReturnsFalse(string contentType)
    {
        MediaContentSignature.Matches(contentType, ReadOnlySpan<byte>.Empty).Should().BeFalse();
    }

    [Fact]
    public void Matches_WhenPngDeclaredAsJpeg_ReturnsFalse()
    {
        MediaContentSignature.Matches(MediaContentTypes.Jpeg, PngHeader).Should().BeFalse();
    }

    [Fact]
    public void Matches_WhenJpegDeclaredAsPng_ReturnsFalse()
    {
        MediaContentSignature.Matches(MediaContentTypes.Png, JpegHeader).Should().BeFalse();
    }

    [Fact]
    public void Matches_WhenPngHeaderIsTruncated_ReturnsFalse()
    {
        MediaContentSignature.Matches(MediaContentTypes.Png, PngHeader.AsSpan(0, 7)).Should().BeFalse();
        MediaContentSignature.Matches(MediaContentTypes.Png, PngHeader.AsSpan(0, 6)).Should().BeFalse();
        MediaContentSignature.Matches(MediaContentTypes.Png, PngHeader.AsSpan(0, 3)).Should().BeFalse();
        MediaContentSignature.Matches(MediaContentTypes.Png, PngHeader.AsSpan(0, 1)).Should().BeFalse();
    }

    [Fact]
    public void Matches_WhenWebpHeaderIsTruncated_ReturnsFalse()
    {
        MediaContentSignature.Matches(MediaContentTypes.Webp, WebpHeader.AsSpan(0, 11)).Should().BeFalse();
    }
}
