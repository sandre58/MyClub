// -----------------------------------------------------------------------
// <copyright file="MediaImageDimensionsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Buffers.Binary;
using FluentAssertions;
using Xunit;

namespace MyClub.Media.Domain.Tests;

public sealed class MediaImageDimensionsTests
{
    private static readonly byte[] Soi = [0xFF, 0xD8];

    [Fact]
    public void TryRead_Png_ReadsIhdr() =>
        AssertRead(MediaContentTypes.Png, Png(30000, 20), 30000, 20);

    [Fact]
    public void TryRead_PngWithoutLeadingIhdr_Fails()
    {
        var png = Png(1, 1);
        "tEXt"u8.CopyTo(png.AsSpan(12));

        AssertUnreadable(MediaContentTypes.Png, png);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    public void TryRead_PngWithInvalidSize_Fails(int width, int height) =>
        AssertUnreadable(MediaContentTypes.Png, Png(width, height));

    [Theory]
    [InlineData(0xC0)]
    [InlineData(0xC1)]
    [InlineData(0xC2)]
    public void TryRead_Jpeg_ReadsFrameHeader(byte marker) =>
        AssertRead(MediaContentTypes.Jpeg, [.. Soi, .. Frame(marker, 640, 480)], 640, 480);

    [Fact]
    public void TryRead_JpegWithLargeMetadata_ReadsFrameHeaderAfterIt()
    {
        var metadata = Segment(0xE2, new byte[65000]);
        byte[] jpeg = [.. Soi, .. metadata, .. metadata, .. Segment(0xC4, new byte[20]), .. Frame(0xC0, 5000, 10)];

        AssertRead(MediaContentTypes.Jpeg, jpeg, 5000, 10);
    }

    // Each prefix is tolerated by libjpeg; misreading one would jump over the frame header it decodes.
    [Theory]
    [InlineData(new byte[] { 0x12, 0x34 })]
    [InlineData(new byte[] { 0xFF, 0x00 })]
    [InlineData(new byte[] { 0xFF, 0xFF, 0xFF })]
    [InlineData(new byte[] { 0xFF, 0x01 })]
    [InlineData(new byte[] { 0xFF, 0xD0 })]
    public void TryRead_JpegWithNoiseBeforeFrame_ReadsTheFirstFrame(byte[] noise)
    {
        byte[] jpeg = [.. Soi, .. noise, .. Frame(0xC0, 30000, 30000), .. Frame(0xC0, 1, 1)];

        AssertRead(MediaContentTypes.Jpeg, jpeg, 30000, 30000);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xD8 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x00 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0xFF, 0xFF })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x11, 0x08 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF })]
    public void TryRead_BrokenJpeg_Fails(byte[] jpeg) => AssertUnreadable(MediaContentTypes.Jpeg, jpeg);

    [Theory]
    [InlineData(0xC3)]
    [InlineData(0xC9)]
    public void TryRead_JpegWithUndecodableFrameType_Fails(byte marker) =>
        AssertUnreadable(MediaContentTypes.Jpeg, [.. Soi, .. Frame(marker, 1, 1), .. Frame(0xC0, 1, 1)]);

    [Fact]
    public void TryRead_LossyWebp_MasksScalingBits() =>
        AssertRead(MediaContentTypes.Webp, Webp(Chunk("VP8 ", Vp8(5000 | 0x4000, 7))), 5000, 7);

    [Fact]
    public void TryRead_LosslessWebp_ReadsSize() =>
        AssertRead(MediaContentTypes.Webp, Webp(Chunk("VP8L", Vp8L(16384, 3))), 16384, 3);

    [Fact]
    public void TryRead_ExtendedWebp_ReadsCanvas()
    {
        var webp = Webp(Chunk("VP8X", Vp8X(800, 600)), Chunk("ICCP", new byte[3]), Chunk("VP8 ", Vp8(800, 600)));

        AssertRead(MediaContentTypes.Webp, webp, 800, 600);
    }

    [Fact]
    public void TryRead_AnimatedWebp_ReadsCanvas()
    {
        var webp = Webp(
            Chunk("VP8X", Vp8X(100, 100)),
            Chunk("ANMF", Frame(Chunk("VP8L", Vp8L(100, 100)), 100, 100)));

        AssertRead(MediaContentTypes.Webp, webp, 100, 100);
    }

    [Fact]
    public void TryRead_ExtendedWebpWithBytesAfterRiff_IgnoresThem()
    {
        byte[] webp = [.. Webp(Chunk("VP8X", Vp8X(8, 8)), Chunk("VP8 ", Vp8(8, 8))), 1, 2, 3];

        AssertRead(MediaContentTypes.Webp, webp, 8, 8);
    }

    [Fact]
    public void TryRead_WebpWithImageLargerThanCanvas_Fails() =>
        AssertUnreadable(MediaContentTypes.Webp, Webp(Chunk("VP8X", Vp8X(8, 8)), Chunk("VP8 ", Vp8(9000, 8))));

    [Fact]
    public void TryRead_WebpWithFrameImageLargerThanFrame_Fails() =>
        AssertUnreadable(
            MediaContentTypes.Webp,
            Webp(Chunk("VP8X", Vp8X(8, 8)), Chunk("ANMF", Frame(Chunk("VP8L", Vp8L(9000, 8)), 8, 8))));

    [Fact]
    public void TryRead_WebpWithFrameOutsideCanvas_Fails() =>
        AssertUnreadable(
            MediaContentTypes.Webp,
            Webp(Chunk("VP8X", Vp8X(8, 8)), Chunk("ANMF", Frame(Chunk("VP8L", Vp8L(9, 8)), 9, 8))));

    [Fact]
    public void TryRead_ExtendedWebpWithoutImage_Fails() =>
        AssertUnreadable(MediaContentTypes.Webp, Webp(Chunk("VP8X", Vp8X(8, 8))));

    [Fact]
    public void TryRead_WebpWithUnknownFirstChunk_Fails() =>
        AssertUnreadable(MediaContentTypes.Webp, Webp(Chunk("JUNK", new byte[12])));

    [Fact]
    public void TryRead_TruncatedPayloads_NeverThrow()
    {
        (string ContentType, byte[] Payload)[] samples =
        [
            (MediaContentTypes.Png, Png(1, 1)),
            (MediaContentTypes.Jpeg, [.. Soi, .. Frame(0xC0, 1, 1)]),
            (MediaContentTypes.Webp,
                Webp(Chunk("VP8X", Vp8X(8, 8)), Chunk("ANMF", Frame(Chunk("VP8L", Vp8L(8, 8)), 8, 8))))
        ];

        foreach (var (contentType, payload) in samples)
        {
            for (var length = 0; length < payload.Length; length++)
            {
                var act = () => MediaImageDimensions.TryRead(contentType, payload.AsSpan(0, length), out _, out _);

                act.Should().NotThrow($"{contentType} cut at {length}");
            }
        }
    }

    [Theory]
    [InlineData(4096, 4096, false)]
    [InlineData(4097, 1, true)]
    [InlineData(1, 4097, true)]
    public void EnsureImageDimensionsAllowed_AppliesTheLimitPerSide(int width, int height, bool refused)
    {
        var act = () => MediaPolicies.EnsureImageDimensionsAllowed(width, height);

        if (refused)
        {
            act.Should().Throw<DomainException>().Which.Code.Should().Be(MediaErrorCodes.ImageDimensionsTooLarge);
        }
        else
        {
            act.Should().NotThrow();
        }
    }

    private static void AssertRead(string contentType, byte[] payload, int width, int height)
    {
        MediaImageDimensions.TryRead(contentType, payload, out var actualWidth, out var actualHeight)
            .Should().BeTrue();
        (actualWidth, actualHeight).Should().Be((width, height));
    }

    private static void AssertUnreadable(string contentType, byte[] payload) =>
        MediaImageDimensions.TryRead(contentType, payload, out _, out _).Should().BeFalse();

    private static byte[] Png(int width, int height)
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, .. "IHDR"u8, .. new byte[13]];
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);
        return png;
    }

    private static byte[] Segment(byte marker, byte[] data)
    {
        var length = data.Length + 2;
        return [0xFF, marker, (byte)(length >> 8), (byte)length, .. data];
    }

    private static byte[] Frame(byte marker, int width, int height) =>
        Segment(marker, [8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 1, 1, 0x11, 0]);

    private static byte[] Webp(params byte[][] chunks)
    {
        var body = chunks.SelectMany(chunk => chunk).ToArray();
        byte[] webp = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, .. body];
        BinaryPrimitives.WriteInt32LittleEndian(webp.AsSpan(4), body.Length + 4);
        return webp;
    }

    private static byte[] Chunk(string type, byte[] data)
    {
        byte[] chunk = [.. type.Select(character => (byte)character), 0, 0, 0, 0, .. data, .. new byte[data.Length & 1]];
        BinaryPrimitives.WriteInt32LittleEndian(chunk.AsSpan(4), data.Length);
        return chunk;
    }

    private static byte[] Vp8(int width, int height) =>
        [0, 0, 0, 0x9D, 0x01, 0x2A, (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8)];

    private static byte[] Vp8L(int width, int height)
    {
        byte[] data = [0x2F, 0, 0, 0, 0];
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(1), (width - 1) | ((height - 1) << 14));
        return data;
    }

    private static byte[] Vp8X(int width, int height) => [0, 0, 0, 0, .. UInt24(width - 1), .. UInt24(height - 1)];

    private static byte[] Frame(byte[] image, int width, int height) =>
        [.. new byte[6], .. UInt24(width - 1), .. UInt24(height - 1), .. new byte[4], .. image];

    private static byte[] UInt24(int value) => [(byte)value, (byte)(value >> 8), (byte)(value >> 16)];
}
