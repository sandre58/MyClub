// -----------------------------------------------------------------------
// <copyright file="SwissDrawResolutionMetadata.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Trace metadata stored on a Swiss draw resolution.
/// </summary>
public sealed record SwissDrawResolutionMetadata
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SwissDrawResolutionMetadata"/> class.
    /// </summary>
    /// <param name="origin">Random or manual origin.</param>
    /// <param name="randomSeed">RNG seed when <paramref name="origin"/> is Random.</param>
    /// <param name="generatedAt">When the resolution was last produced.</param>
    public SwissDrawResolutionMetadata(
        SwissDrawOrigin origin,
        int? randomSeed,
        DateTimeOffset generatedAt)
    {
        if (!Enum.IsDefined(origin))
        {
            throw new DomainException(
                "Swiss draw origin is unknown.",
                StageErrorCodes.DrawResolutionInvalid);
        }

        if (origin == SwissDrawOrigin.Random && randomSeed is null)
        {
            throw new DomainException(
                "Random Swiss draws require a recorded seed.",
                StageErrorCodes.DrawResolutionInvalid);
        }

        if (origin == SwissDrawOrigin.Manual && randomSeed is not null)
        {
            throw new DomainException(
                "Manual Swiss draws cannot carry a random seed.",
                StageErrorCodes.DrawResolutionInvalid);
        }

        Origin = origin;
        RandomSeed = randomSeed;
        GeneratedAt = generatedAt;
    }

    /// <summary>
    /// Gets the origin.
    /// </summary>
    public SwissDrawOrigin Origin { get; }

    /// <summary>
    /// Gets the recorded seed for random draws.
    /// </summary>
    public int? RandomSeed { get; }

    /// <summary>
    /// Gets when the resolution was produced.
    /// </summary>
    public DateTimeOffset GeneratedAt { get; }

    /// <summary>
    /// Returns an independent copy with manual origin.
    /// </summary>
    public static SwissDrawResolutionMetadata WithManualOrigin(DateTimeOffset at) =>
        new(SwissDrawOrigin.Manual, null, at);
}
