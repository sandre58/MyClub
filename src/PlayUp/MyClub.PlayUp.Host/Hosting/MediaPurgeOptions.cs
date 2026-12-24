// -----------------------------------------------------------------------
// <copyright file="MediaPurgeOptions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Hosting;

/// <summary>
/// Settings of the purge of unreferenced media.
/// </summary>
internal sealed class MediaPurgeOptions
{
    /// <summary>
    /// Configuration section key.
    /// </summary>
    public const string ConfigKey = "Media:Purge";

    // Far longer than the time between the claim of a media and the commit of the reference to it.
    private static readonly TimeSpan MinimumDelay = TimeSpan.FromHours(1);

    public bool Enabled { get; set; } = true;

    public TimeSpan Delay { get; set; } = TimeSpan.FromHours(24);

    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(24);

    public void Validate()
    {
        if (Delay < MinimumDelay)
        {
            throw new InvalidOperationException($"Media purge delay must be at least {MinimumDelay}.");
        }

        // Upper bound of PeriodicTimer.
        if (Interval <= TimeSpan.Zero || Interval > TimeSpan.FromDays(49))
        {
            throw new InvalidOperationException("Media purge interval must be between zero (excluded) and 49 days.");
        }
    }
}
