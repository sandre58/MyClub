// -----------------------------------------------------------------------
// <copyright file="StageLifecycleTransitions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Declarative table of stage lifecycle transitions: allowed source statuses, target status, and refusal code.
/// </summary>
public static class StageLifecycleTransitions
{
    private static readonly TransitionDefinition[] Definitions =
    [
        new(
            StageTransition.Prepare,
            [StageStatus.Draft],
            StageStatus.Ready,
            StageErrorCodes.InvalidTransition,
            "Stage can only be prepared from Draft."),
        new(
            StageTransition.Start,
            [StageStatus.Ready],
            StageStatus.Running,
            StageErrorCodes.InvalidTransition,
            "Stage can only be started from Ready."),
        new(
            StageTransition.Suspend,
            [StageStatus.Running],
            StageStatus.Suspended,
            StageErrorCodes.InvalidTransition,
            "Stage can only be suspended from Running."),
        new(
            StageTransition.Resume,
            [StageStatus.Suspended],
            StageStatus.Running,
            StageErrorCodes.InvalidTransition,
            "Stage can only be resumed from Suspended."),
        new(
            StageTransition.Complete,
            [StageStatus.Running, StageStatus.Suspended],
            StageStatus.Completed,
            StageErrorCodes.CompletionNotAllowed,
            "Stage cannot be completed from '{0}'."),
        new(
            StageTransition.RevertToDraft,
            [StageStatus.Ready],
            StageStatus.Draft,
            StageErrorCodes.InvalidTransition,
            "Stage can only revert to Draft from Ready."),
        new(
            StageTransition.RevertToReady,
            [StageStatus.Running, StageStatus.Suspended],
            StageStatus.Ready,
            StageErrorCodes.RevertToReadyNotAllowed,
            "Stage cannot revert to Ready from '{0}'."),
    ];

    /// <summary>
    /// Returns whether <paramref name="status"/> may apply <paramref name="transition"/>.
    /// An undefined transition is not allowed. Does not throw.
    /// </summary>
    /// <param name="status">The current stage status.</param>
    /// <param name="transition">The lifecycle command.</param>
    /// <returns><see langword="true"/> when the source status is allowed.</returns>
    public static bool IsAllowed(StageStatus status, StageTransition transition) =>
        TryGet(transition, out var definition) && definition.Sources.Contains(status);

    /// <summary>
    /// Gets the status reached when <paramref name="transition"/> is applied.
    /// </summary>
    /// <param name="transition">The lifecycle command.</param>
    /// <returns>The target status.</returns>
    public static StageStatus TargetStatus(StageTransition transition) =>
        Require(transition).Target;

    /// <summary>
    /// Gets the stable refusal code when <paramref name="transition"/> is not allowed from the current status.
    /// </summary>
    /// <param name="transition">The lifecycle command.</param>
    /// <returns>
    /// <see cref="StageErrorCodes.InvalidTransition"/>,
    /// <see cref="StageErrorCodes.CompletionNotAllowed"/>, or
    /// <see cref="StageErrorCodes.RevertToReadyNotAllowed"/>.
    /// </returns>
    public static string RefusalCode(StageTransition transition) =>
        Require(transition).RefusalCode;

    /// <summary>
    /// Throws when <paramref name="status"/> cannot apply <paramref name="transition"/>.
    /// </summary>
    /// <param name="status">The current stage status.</param>
    /// <param name="transition">The lifecycle command.</param>
    public static void EnsureAllowed(StageStatus status, StageTransition transition)
    {
        var definition = Require(transition);
        if (definition.Sources.Contains(status))
        {
            return;
        }

        throw new DomainException(definition.RefusalMessage(status), definition.RefusalCode);
    }

    private static TransitionDefinition Require(StageTransition transition) =>
        TryGet(transition, out var definition)
            ? definition
            : throw new ArgumentOutOfRangeException(nameof(transition), transition, "Unknown stage transition.");

    private static bool TryGet(StageTransition transition, out TransitionDefinition definition)
    {
        foreach (var candidate in Definitions)
        {
            if (candidate.Transition == transition)
            {
                definition = candidate;
                return true;
            }
        }

        definition = default;
        return false;
    }

    private readonly record struct TransitionDefinition(
        StageTransition Transition,
        StageStatus[] Sources,
        StageStatus Target,
        string RefusalCode,
        string MessageFormat)
    {
        public string RefusalMessage(StageStatus status) =>
            MessageFormat.Contains("{0}", StringComparison.Ordinal)
                ? string.Format(System.Globalization.CultureInfo.InvariantCulture, MessageFormat, status)
                : MessageFormat;
    }
}
