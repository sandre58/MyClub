// -----------------------------------------------------------------------
// <copyright file="FormPathResolutionKey.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Builds a stable content fingerprint for a <see cref="QualificationPath"/> /
/// <see cref="ProgressionPath"/> feeding population or ForForm. Does not use Path.Order (expansion ordinal is
/// fragile).
/// </summary>
public static class FormPathResolutionKey
{
    /// <summary>
    /// Fingerprint for a qualification path owned by <paramref name="sourceStageId" /> (population or ForForm).
    /// </summary>
    public static string FromQualification(StageId sourceStageId, QualificationPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Destination is { TargetsForm: false, TargetsPopulation: false })
        {
            throw new DomainException(
                "Qualification path resolution key requires a population or ForForm destination.",
                StageErrorCodes.FormPathInvalid);
        }

        var sb = new StringBuilder(128);
        ResolutionPathPrefixBuilder.AppendQualificationPrefix(sb, sourceStageId, path);
        return sb.ToString();
    }

    /// <summary>
    /// Fingerprint for a progression ForForm path owned by <paramref name="sourceStageId" />.
    /// </summary>
    public static string FromProgression(StageId sourceStageId, ProgressionPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!path.Destination.TargetsForm)
        {
            throw new DomainException(
                "Form path resolution key requires a ForForm progression destination.",
                StageErrorCodes.FormPathInvalid);
        }

        var sb = new StringBuilder(96);
        ResolutionPathPrefixBuilder.AppendProgressionPrefix(sb, sourceStageId, path);
        return sb.ToString();
    }
}
