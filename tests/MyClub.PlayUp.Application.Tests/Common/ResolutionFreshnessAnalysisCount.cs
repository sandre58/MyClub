// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessAnalysisCount.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;

namespace MyClub.PlayUp.Application.Tests.Common;

/// <summary>
/// Measures <see cref="ResolutionFreshnessInspection.Inspect"/> calls during an action while
/// holding the same gate Inspect uses, so parallel test threads cannot inflate the count.
/// </summary>
internal static class ResolutionFreshnessAnalysisCount
{
    internal static int Measure(Action action)
    {
        lock (ResolutionFreshnessInspection.FullAnalysisCountGateForTests)
        {
            ResolutionFreshnessInspection.ResetFullAnalysisCountForTests();
            try
            {
                ResolutionFreshnessInspection.BeginMeasuringFullAnalysisCountForTests();
                action();
                return ResolutionFreshnessInspection.FullAnalysisCountForTests;
            }
            finally
            {
                ResolutionFreshnessInspection.EndMeasuringFullAnalysisCountForTests();
            }
        }
    }
}
