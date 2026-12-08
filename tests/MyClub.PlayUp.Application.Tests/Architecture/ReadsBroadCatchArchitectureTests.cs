// -----------------------------------------------------------------------
// <copyright file="ReadsBroadCatchArchitectureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Architecture;

/// <summary>
/// Read projections must not swallow every exception: a bare <c>catch (Exception)</c> hides programming errors
/// as a silently wrong attention or qualification result. Only business failures are tolerated there.
/// </summary>
public sealed class ReadsBroadCatchArchitectureTests
{
    private const string ReadsFolder = "src/PlayUp/MyClub.PlayUp.Application/Reads";

    [Fact]
    public void Read_projections_catch_only_business_exceptions()
    {
        var root = FindRepositoryRoot();
        var readsDirectory = Path.Combine(root, ReadsFolder.Replace('/', Path.DirectorySeparatorChar));
        var violations = new List<string>();

        foreach (var file in Directory.EnumerateFiles(readsDirectory, "*.cs", SearchOption.AllDirectories))
        {
            var unit = CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file).GetCompilationUnitRoot();
            foreach (var catchClause in unit.DescendantNodes().OfType<CatchClauseSyntax>())
            {
                var catchesEverything = catchClause.Declaration is null
                                        || catchClause.Declaration.Type.ToString() is "Exception" or "System.Exception";
                if (catchesEverything && catchClause.Filter is null)
                {
                    var line = catchClause.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    violations.Add($"{Path.GetRelativePath(root, file)}:{line}");
                }
            }
        }

        violations.Should().BeEmpty(
            "catch only DomainException / ApplicationFailureException in read projections, "
            + "so programming errors surface instead of producing silently wrong results");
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
