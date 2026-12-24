// -----------------------------------------------------------------------
// <copyright file="MediaImageDimensions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Buffers.Binary;

namespace MyClub.Media.Domain;

/// <summary>
/// Reads the pixel dimensions declared by a PNG, JPEG, or WebP payload, without decoding the image.
/// </summary>
/// <remarks>
/// A payload whose headers are missing, truncated, or contradictory has no readable dimensions.
/// </remarks>
public static class MediaImageDimensions
{
    private const int PngHeaderLength = 29;
    private const int WebpHeaderLength = 12;
    private const int ChunkHeaderLength = 8;
    private const int Vp8XLength = 10;
    private const int AnimationFrameHeaderLength = 16;

    /// <summary>
    /// Reads the dimensions of <paramref name="payload" />.
    /// </summary>
    /// <param name="contentType">Normalized allowlisted content type.</param>
    /// <param name="payload">Complete payload; its signature must already match <paramref name="contentType" />.</param>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <returns><see langword="true" /> when both dimensions are readable and positive.</returns>
    public static bool TryRead(string contentType, ReadOnlySpan<byte> payload, out int width, out int height)
    {
        ArgumentNullException.ThrowIfNull(contentType);

        width = 0;
        height = 0;

        var read = contentType switch
        {
            MediaContentTypes.Png => TryReadPng(payload, out width, out height),
            MediaContentTypes.Jpeg => TryReadJpeg(payload, out width, out height),
            MediaContentTypes.Webp => TryReadWebp(payload, out width, out height),
            _ => false
        };

        return read && width > 0 && height > 0;
    }

    private static bool TryReadPng(ReadOnlySpan<byte> payload, out int width, out int height)
    {
        width = 0;
        height = 0;

        // IHDR must be the first chunk, right after the 8-byte signature.
        if (payload.Length < PngHeaderLength
            || BinaryPrimitives.ReadUInt32BigEndian(payload[8..]) != 13
            || !payload.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            return false;
        }

        // Values above int.MaxValue are invalid in PNG and come out negative here.
        width = BinaryPrimitives.ReadInt32BigEndian(payload[16..]);
        height = BinaryPrimitives.ReadInt32BigEndian(payload[20..]);
        return true;
    }

    // Markers are located the way libjpeg locates them (stray bytes, fill bytes, and stuffed zeros are
    // skipped). A stricter or looser walk could report a frame header other than the one a browser decodes.
    private static bool TryReadJpeg(ReadOnlySpan<byte> payload, out int width, out int height)
    {
        width = 0;
        height = 0;
        var position = 2;

        while (TryReadMarker(payload, ref position, out var marker))
        {
            switch (marker)
            {
                // Stuffed zero, TEM and restart markers carry no length.
                case 0x00 or 0x01 or (>= 0xD0 and <= 0xD7):
                    continue;

                // A second start of image, the end of image, or a scan before any frame header.
                case 0xD8 or 0xD9 or 0xDA:
                    return false;
            }

            if (payload.Length - position < 2)
            {
                return false;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(payload[position..]);
            if (length < 2 || length > payload.Length - position)
            {
                return false;
            }

            switch (marker)
            {
                // Baseline, extended and progressive frame headers: precision, height, width.
                case 0xC0 or 0xC1 or 0xC2 when length >= 8:
                    height = BinaryPrimitives.ReadUInt16BigEndian(payload[(position + 3)..]);
                    width = BinaryPrimitives.ReadUInt16BigEndian(payload[(position + 5)..]);
                    return true;

                // Other frame types are not decoded by browsers. DHT (C4) and DAC (CC) are tables.
                case >= 0xC0 and <= 0xCF when marker is not (0xC4 or 0xCC):
                    return false;

                default:
                    position += length;
                    break;
            }
        }

        return false;
    }

    private static bool TryReadMarker(ReadOnlySpan<byte> payload, ref int position, out byte marker)
    {
        marker = 0;

        while (position < payload.Length && payload[position] != 0xFF)
        {
            position++;
        }

        while (position < payload.Length && payload[position] == 0xFF)
        {
            position++;
        }

        if (position >= payload.Length)
        {
            return false;
        }

        marker = payload[position++];
        return true;
    }

    private static bool TryReadWebp(ReadOnlySpan<byte> payload, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (payload.Length < WebpHeaderLength + ChunkHeaderLength)
        {
            return false;
        }

        var first = payload[WebpHeaderLength..];
        var data = first[ChunkHeaderLength..];
        var type = first[..4];

        if (!type.SequenceEqual("VP8X"u8))
        {
            return TryReadBitstream(type, data, out width, out height);
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(first[4..]) != Vp8XLength || data.Length < Vp8XLength)
        {
            return false;
        }

        width = ReadUInt24(data[4..]) + 1;
        height = ReadUInt24(data[7..]) + 1;

        // Bytes after the declared RIFF size are not part of the image.
        var end = BinaryPrimitives.ReadUInt32LittleEndian(payload[4..]) + 8L;
        const int firstImageChunk = WebpHeaderLength + ChunkHeaderLength + Vp8XLength;

        return end >= firstImageChunk
               && end <= payload.Length
               && ImagesFitCanvas(payload[firstImageChunk..(int)end], width, height);
    }

    // The canvas is only a declaration: the bitstreams it holds carry their own dimensions.
    private static bool ImagesFitCanvas(ReadOnlySpan<byte> chunks, int canvasWidth, int canvasHeight)
    {
        var images = 0;

        while (chunks.Length > 0)
        {
            if (!TryTakeChunk(ref chunks, out var type, out var data))
            {
                return false;
            }

            if (type.SequenceEqual("ANMF"u8))
            {
                if (!FrameFitsCanvas(data, canvasWidth, canvasHeight))
                {
                    return false;
                }

                images++;
            }
            else if (IsBitstream(type))
            {
                if (!BitstreamFits(type, data, canvasWidth, canvasHeight))
                {
                    return false;
                }

                images++;
            }
        }

        return images > 0;
    }

    private static bool FrameFitsCanvas(ReadOnlySpan<byte> frame, int canvasWidth, int canvasHeight)
    {
        if (frame.Length < AnimationFrameHeaderLength)
        {
            return false;
        }

        // Offsets are stored halved, sizes minus one.
        var x = ReadUInt24(frame) * 2L;
        var y = ReadUInt24(frame[3..]) * 2L;
        var width = ReadUInt24(frame[6..]) + 1;
        var height = ReadUInt24(frame[9..]) + 1;

        if (x + width > canvasWidth || y + height > canvasHeight)
        {
            return false;
        }

        var chunks = frame[AnimationFrameHeaderLength..];
        var images = 0;

        while (chunks.Length > 0)
        {
            if (!TryTakeChunk(ref chunks, out var type, out var data))
            {
                return false;
            }

            if (!IsBitstream(type))
            {
                continue;
            }

            if (!BitstreamFits(type, data, width, height))
            {
                return false;
            }

            images++;
        }

        return images > 0;
    }

    private static bool TryTakeChunk(
        ref ReadOnlySpan<byte> chunks,
        out ReadOnlySpan<byte> type,
        out ReadOnlySpan<byte> data)
    {
        type = default;
        data = default;

        if (chunks.Length < ChunkHeaderLength)
        {
            return false;
        }

        var size = BinaryPrimitives.ReadUInt32LittleEndian(chunks[4..]);
        if (size > chunks.Length - ChunkHeaderLength)
        {
            return false;
        }

        type = chunks[..4];
        data = chunks.Slice(ChunkHeaderLength, (int)size);

        // Chunks are padded to an even size; the last pad byte may be missing.
        var next = ChunkHeaderLength + (int)size + (int)(size & 1);
        chunks = chunks[Math.Min(next, chunks.Length)..];
        return true;
    }

    private static bool IsBitstream(ReadOnlySpan<byte> type) =>
        type.SequenceEqual("VP8 "u8) || type.SequenceEqual("VP8L"u8);

    private static bool BitstreamFits(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data, int maxWidth, int maxHeight) =>
        TryReadBitstream(type, data, out var width, out var height) && width <= maxWidth && height <= maxHeight;

    private static bool TryReadBitstream(
        ReadOnlySpan<byte> type,
        ReadOnlySpan<byte> data,
        out int width,
        out int height)
    {
        width = 0;
        height = 0;

        // Lossy: key frame tag, start code, then two 14-bit sizes whose top bits are a scaling hint.
        if (type.SequenceEqual("VP8 "u8))
        {
            if (data.Length < 10 || (data[0] & 1) != 0 || data[3] != 0x9D || data[4] != 0x01 || data[5] != 0x2A)
            {
                return false;
            }

            width = BinaryPrimitives.ReadUInt16LittleEndian(data[6..]) & 0x3FFF;
            height = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]) & 0x3FFF;
            return width > 0 && height > 0;
        }

        // Lossless: signature byte, then two 14-bit sizes stored minus one.
        if (!type.SequenceEqual("VP8L"u8) || data.Length < 5 || data[0] != 0x2F)
        {
            return false;
        }

        var bits = BinaryPrimitives.ReadUInt32LittleEndian(data[1..]);
        width = (int)(bits & 0x3FFF) + 1;
        height = (int)((bits >> 14) & 0x3FFF) + 1;
        return true;
    }

    private static int ReadUInt24(ReadOnlySpan<byte> source) => source[0] | (source[1] << 8) | (source[2] << 16);
}
