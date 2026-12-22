// -----------------------------------------------------------------------
// <copyright file="MatchResultStagesNamespaceIsolationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Architecture;

/// <summary>
/// The <c>Domain.Matches</c> aggregate must not reference <c>Domain.Stages</c>.
/// </summary>
public sealed class MatchResultStagesNamespaceIsolationTests
{
    private const string ForbiddenUsing = "MyClub.PlayUp.Domain.Stages";

    [Fact]
    public void Domain_Matches_folder_does_not_reference_Stages_namespace()
    {
        var repoRoot = FindRepositoryRoot();
        var matchesRoot = Path.Combine(repoRoot, "src", "PlayUp", "MyClub.PlayUp.Domain", "Matches");
        Directory.Exists(matchesRoot).Should().BeTrue();

        var violations = Directory
            .EnumerateFiles(matchesRoot, "*.cs", SearchOption.AllDirectories)
            .Select(path =>
            {
                var relative = Path.GetRelativePath(repoRoot, path).Replace('\\', '/');
                var root = CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetCompilationUnitRoot();
                var usesStages = root.Usings.Any(
                    u => u.Name?.ToString().Equals(ForbiddenUsing, StringComparison.Ordinal) == true);
                return usesStages ? relative : null;
            })
            .Where(relative => relative is not null)
            .ToList();

        violations.Should().BeEmpty(
            "MatchResult and sibling types under Domain/Matches must stay independent of Domain.Stages.");
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MyClub.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
