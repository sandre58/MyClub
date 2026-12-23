// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessAnalysisCount.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;

namespace MyClub.PlayUp.Application.Tests.Common;

/// <summary>
/// Serializes full-analysis counting across test classes.
/// </summary>
internal static class ResolutionFreshnessAnalysisCount
{
    private static readonly object Gate = new();

    internal static int Measure(Action action)
    {
        lock (Gate)
        {
            ResolutionFreshnessInspection.ResetFullAnalysisCountForTests();
            ResolutionFreshnessInspection.SetCountFullAnalysisOnThisThreadForTests(true);
            try
            {
                action();
                return ResolutionFreshnessInspection.FullAnalysisCountForTests;
            }
            finally
            {
                ResolutionFreshnessInspection.SetCountFullAnalysisOnThisThreadForTests(false);
            }
        }
    }
}
