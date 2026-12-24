// -----------------------------------------------------------------------
// <copyright file="MediaContentSignature.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.Media.Domain;

/// <summary>
/// Matches the leading bytes of a payload against the signature of an allowlisted image type.
/// </summary>
public static class MediaContentSignature
{
    /// <summary>
    /// Number of leading bytes required to recognise PNG, JPEG, or WebP.
    /// </summary>
    public const int HeaderLength = 12;

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> JpegSignature => [0xFF, 0xD8, 0xFF];

    private static ReadOnlySpan<byte> Riff => "RIFF"u8;

    private static ReadOnlySpan<byte> Webp => "WEBP"u8;

    /// <summary>
    /// Returns whether <paramref name="header" /> starts with the signature of <paramref name="contentType" />.
    /// </summary>
    /// <param name="contentType">Normalized allowlisted content type.</param>
    /// <param name="header">Leading payload bytes (may be shorter than the signature).</param>
    /// <returns>
    /// <see langword="true" /> when the header matches the declared type; otherwise <see langword="false" />.
    /// </returns>
    public static bool Matches(string contentType, ReadOnlySpan<byte> header)
    {
        ArgumentNullException.ThrowIfNull(contentType);

        return contentType switch
        {
            MediaContentTypes.Png => StartsWith(header, PngSignature),
            MediaContentTypes.Jpeg => StartsWith(header, JpegSignature),
            MediaContentTypes.Webp => IsWebp(header),
            _ => false
        };
    }

    private static bool StartsWith(ReadOnlySpan<byte> header, ReadOnlySpan<byte> signature) =>
        header.Length >= signature.Length && header[..signature.Length].SequenceEqual(signature);

    private static bool IsWebp(ReadOnlySpan<byte> header) =>
        header.Length >= HeaderLength
        && header[..4].SequenceEqual(Riff)
        && header.Slice(8, 4).SequenceEqual(Webp);
}
