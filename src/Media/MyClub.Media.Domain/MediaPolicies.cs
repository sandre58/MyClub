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
