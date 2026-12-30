// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorPipelineMethodScanner.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

/// <summary>
/// Shared source scanner for <see cref="MyClub.PlayUp.Application.Pipeline.UseCaseExecutor"/> architecture tests.
/// </summary>
/// <remarks>
/// The body of a public method includes the bodies of the non-public <c>UseCaseExecutor</c> methods it reaches,
/// across all partial files, so that a save, a lock or a load made by a helper is attributed to its callers.
/// Comments are not part of a body.
/// </remarks>
internal static class UseCaseExecutorPipelineMethodScanner
{
    private const string ExecutorTypeName = "UseCaseExecutor";

    public static IReadOnlyList<PipelineMethod> LoadPublicMethods()
    {
        var sources = Directory.GetFiles(ResolvePipelineDirectory(), $"{ExecutorTypeName}*.cs")
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)));

        var methods = ExtractPublicMethods(sources);
        methods.Should().NotBeEmpty("an architecture guard that inspects no method protects nothing");
        return methods;
    }

    public static IReadOnlyList<PipelineMethod> ExtractPublicMethods(
        IEnumerable<(string FileName, string Source)> sources)
    {
        var declarations = sources
            .SelectMany(source => CSharpSyntaxTree.ParseText(source.Source)
                .GetRoot()
                .DescendantNodes()
                .OfType<ClassDeclarationSyntax>()
                .Where(type => type.Identifier.ValueText == ExecutorTypeName)
                .SelectMany(type => type.Members.OfType<MethodDeclarationSyntax>())
                .Select(method => (source.FileName, Method: method)))
            .ToArray();

        var helpers = declarations
            .Where(declaration => !IsPublic(declaration.Method))
            .ToLookup(
                declaration => declaration.Method.Identifier.ValueText,
                declaration => declaration.Method,
                StringComparer.Ordinal);

        return
        [
            .. declarations
                .Where(declaration => IsPublic(declaration.Method))
                .Select(declaration => new PipelineMethod(
                    declaration.Method.Identifier.ValueText,
                    declaration.FileName,
                    ExpandBody(declaration.Method, helpers)))
        ];
    }

    public static string ResolvePipelineDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MyClub.slnx")))
            {
                var pipeline = Path.Combine(
                    directory.FullName,
                    "src",
                    "PlayUp",
                    "MyClub.PlayUp.Application",
                    "Pipeline");
                Directory.Exists(pipeline).Should().BeTrue($"expected UseCaseExecutor sources at {pipeline}");
                return pipeline;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate MyClub.slnx from test output directory.");
    }

    private static bool IsPublic(MethodDeclarationSyntax method) => method.Modifiers.Any(SyntaxKind.PublicKeyword);

    private static string ExpandBody(
        MethodDeclarationSyntax method,
        ILookup<string, MethodDeclarationSyntax> helpers)
    {
        var bodies = new List<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<MethodDeclarationSyntax>([method]);
        while (pending.TryDequeue(out var current))
        {
            SyntaxNode? body = (SyntaxNode?)current.Body ?? current.ExpressionBody;
            if (body is null)
            {
                continue;
            }

            bodies.Add(string.Concat(body.DescendantTokens().Select(token => token.Text)));
            foreach (var name in body.DescendantNodes().OfType<SimpleNameSyntax>().Where(IsOwnMemberReference))
            {
                var helperName = name.Identifier.ValueText;
                if (!visited.Add(helperName))
                {
                    continue;
                }

                foreach (var helper in helpers[helperName])
                {
                    pending.Enqueue(helper);
                }
            }
        }

        return string.Join('\n', bodies);
    }

    /// <summary>A bare or <c>this.</c> name: an invocation or a method group of the executor itself.</summary>
    private static bool IsOwnMemberReference(SimpleNameSyntax name) =>
        name.Parent switch
        {
            MemberAccessExpressionSyntax access when access.Name == name => access.Expression is ThisExpressionSyntax,
            MemberBindingExpressionSyntax => false,
            _ => true
        };

    internal sealed record PipelineMethod(string Name, string FileName, string Body);
}
