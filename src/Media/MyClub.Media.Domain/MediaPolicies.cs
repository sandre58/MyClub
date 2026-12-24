// -----------------------------------------------------------------------
// <copyright file="MediaPolicies.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.Media.Domain;

/// <summary>
/// Media size and naming policies for the current product allowlist.
/// </summary>
public static class MediaPolicies
{
    /// <summary>
    /// Maximum payload size in bytes (2 MiB).
    /// </summary>
    public const long MaxByteSize = 2L * 1024 * 1024;

    /// <summary>
    /// Maximum width and height of an image, in pixels.
    /// </summary>
    public const int MaxImageDimension = 4096;

    /// <summary>
    /// Maximum length of the sanitized original file name.
    /// </summary>
    public const int MaxOriginalNameLength = 255;

    /// <summary>
    /// Validates that <paramref name="byteSize" /> is within allowed bounds.
    /// </summary>
    /// <param name="byteSize">Payload size in bytes.</param>
    public static void EnsureByteSizeAllowed(long byteSize)
    {
        switch (byteSize)
        {
            case <= 0:
                throw new DomainException(
                    "Media byte size must be greater than zero.",
                    MediaErrorCodes.InvalidByteSize);
            case > MaxByteSize:
                throw new DomainException(
                    $"Media payload exceeds the maximum of {MaxByteSize} bytes.",
                    MediaErrorCodes.PayloadTooLarge);
        }
    }

    /// <summary>
    /// Validates that neither dimension exceeds <see cref="MaxImageDimension" />.
    /// </summary>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    public static void EnsureImageDimensionsAllowed(int width, int height)
    {
        if (width > MaxImageDimension || height > MaxImageDimension)
        {
            throw new DomainException(
                $"Image dimensions {width}x{height} exceed the maximum of {MaxImageDimension} pixels per side.",
                MediaErrorCodes.ImageDimensionsTooLarge);
        }
    }

    /// <summary>
    /// Sanitizes an optional original file name for metadata storage. Control characters are removed.
    /// </summary>
    /// <param name="originalName">Caller-supplied file name.</param>
    /// <returns>A safe file name, or <see langword="null" />.</returns>
    public static string? SanitizeOriginalName(string? originalName)
    {
        if (string.IsNullOrWhiteSpace(originalName))
        {
            return null;
        }

        // The database cannot store a null character in text.
        var printable = string.Concat(originalName.Where(character => !char.IsControl(character)));
        var trimmed = Path.GetFileName(printable.Trim());
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed.Length > MaxOriginalNameLength ? throw new DomainException($"Original file name cannot exceed {MaxOriginalNameLength} characters.", MediaErrorCodes.InvalidOriginalName) : trimmed;
    }
}
