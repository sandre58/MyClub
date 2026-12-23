// -----------------------------------------------------------------------
// <copyright file="CommandReadsIsolationArchitectureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Architecture;

/// <summary>
/// Dependencies go from <c>Application.Reads</c> to the command side, never the reverse.
/// <c>Pipeline</c> is excluded: it composes reads and commands.
/// </summary>
public sealed class CommandReadsIsolationArchitectureTests
{
    private static readonly string[] CommandFolders =
        ["Abstractions", "Common", "Competitions", "Matches", "Stages", "Standings"];

    /// <summary>
    /// Both start gates measure cup pair placement with <c>CupEntryRoundPairPlacementGauge</c>, which is computed
    /// from the schematic read projection. Separating them requires a rewrite, not a move.
    /// </summary>
    private static readonly string[] JustifiedExceptions =
        ["Stages/CupCanonicalEntryRoundStartGate.cs", "Stages/StageStartReadinessGuard.cs"];

    [Fact]
    public void Command_folders_do_not_reference_the_Reads_namespace()
    {
        var applicationRoot = Path.Combine(FindRepositoryRoot(), "src", "PlayUp", "MyClub.PlayUp.Application");

        var references = CommandFolders
            .SelectMany(folder => Directory.EnumerateFiles(
                Path.Combine(applicationRoot, folder),
                "*.cs",
                SearchOption.AllDirectories))
            .Where(ReferencesReads)
            .Select(path => Path.GetRelativePath(applicationRoot, path).Replace('\\', '/'))
            .ToList();

        references.Should().BeEquivalentTo(
            JustifiedExceptions,
            "logic used by commands belongs on the command side; remove an exception once it is no longer needed.");
    }

    private static bool ReferencesReads(string path)
    {
        var root = CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetCompilationUnitRoot();

        // Using directives and qualified names, not comments.
        return root.DescendantNodes()
            .Any(node => node switch
            {
                QualifiedNameSyntax name => IsReads(name.ToString()),
                MemberAccessExpressionSyntax access => IsReads(access.ToString()),
                _ => false
            });
    }

    private static bool IsReads(string name) =>
        name.EndsWith("Application.Reads", StringComparison.Ordinal) || name.StartsWith("Reads.", StringComparison.Ordinal);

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
