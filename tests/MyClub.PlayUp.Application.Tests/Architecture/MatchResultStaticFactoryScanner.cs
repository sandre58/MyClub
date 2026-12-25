// -----------------------------------------------------------------------
// <copyright file="MatchResultStaticFactoryScanner.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Tests.Architecture;

/// <summary>
/// Semantically scans all <c>src/</c> C# for calls to confrontation-tie
/// <see cref="MyClub.PlayUp.Domain.Matches.MatchResult"/> and
/// <see cref="ConfrontationTiePenaltyShootoutFactory"/> factories.
/// </summary>
/// <remarks>
/// Reflection (<c>GetMethod</c> / <c>Invoke</c> / <c>Activator</c>) bypasses this guard; that limitation is accepted
/// and documented on the architecture tests.
/// </remarks>
internal static class MatchResultStaticFactoryScanner
{
    private const string MatchResultShootoutFactoryMethod = "CreateConfrontationTieShootout";
    private const string RehydrateMethod = "Rehydrate";
    private const string ConfrontationTieCreateMethod = "Create";

    private static readonly Dictionary<string, HashSet<string>> AllowedPathsByTrackedSymbol = new(StringComparer.Ordinal)
    {
        [MatchResultShootoutFactoryMethod] =
        [
            with(StringComparer.OrdinalIgnoreCase),
            "src/PlayUp/MyClub.PlayUp.Domain/Matches/MatchResult.cs",
            "src/PlayUp/MyClub.PlayUp.Domain/Stages/Outcome/ConfrontationTiePenaltyShootoutFactory.cs"
        ],
        [RehydrateMethod] =
        [
            with(StringComparer.OrdinalIgnoreCase),
            "src/PlayUp/MyClub.PlayUp.Domain/Matches/MatchResult.cs",
            "src/PlayUp/MyClub.PlayUp.Infrastructure/Persistence/Converters/MatchResultJson.cs",
            "src/PlayUp/MyClub.PlayUp.Infrastructure/Persistence/Converters/MatchResultJsonConverter.cs"
        ],
        [$"{nameof(ConfrontationTiePenaltyShootoutFactory)}.{ConfrontationTieCreateMethod}"] =
        [
            with(StringComparer.OrdinalIgnoreCase),
            "src/PlayUp/MyClub.PlayUp.Domain/Stages/Outcome/ConfrontationTiePenaltyShootoutFactory.cs",
            "src/PlayUp/MyClub.PlayUp.Application/Matches/ConfrontationTiePenaltyShootoutEligibility.cs"
        ]
    };

    public static IReadOnlyList<string> DiscoverPublicMatchResultStaticFactoryNames() =>
    [
        .. typeof(MatchResult)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.ReturnType == typeof(MatchResult))
            .Select(method => method.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
    ];

    public static IReadOnlyList<string> DiscoverPublicConfrontationTieFactoryMethodNames() =>
    [
        .. typeof(ConfrontationTiePenaltyShootoutFactory)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.ReturnType == typeof(MatchResult))
            .Select(method => method.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
    ];

    public static IReadOnlyList<string> ScanRepository(string repoRoot)
    {
        var srcRoot = Path.Combine(repoRoot, "src");
        if (!Directory.Exists(srcRoot))
        {
            return [];
        }

        var sourcePaths = Directory
            .EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains("/Migrations/", StringComparison.Ordinal))
            .ToList();

        var trees = sourcePaths
            .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path))
            .ToImmutableArray();

        var references = BuildMetadataReferences(repoRoot);
        var compilation = CSharpCompilation.Create(
            "ProductSemanticScan",
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var violations = new List<string>();
        foreach (var tree in trees)
        {
            var relative = Path.GetRelativePath(repoRoot, tree.FilePath).Replace('\\', '/');
            var model = compilation.GetSemanticModel(tree, true);
            violations.AddRange(FindViolations(model, tree.GetRoot(), relative));
        }

        return violations;
    }

    public static IReadOnlyList<string> FindViolations(
        string source,
        string relativePath,
        IReadOnlyList<MetadataReference>? extraReferences = null)
    {
        var tree = CSharpSyntaxTree.ParseText(source, path: relativePath);
        var references = extraReferences is { Count: > 0 }
            ? extraReferences
            : BuildMetadataReferences(FindRepositoryRootFromCaller());
        var compilation = CSharpCompilation.Create(
            "MyClub.PlayUp.Infrastructure",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var model = compilation.GetSemanticModel(tree, true);
        return [.. FindViolations(model, tree.GetRoot(), relativePath)];
    }

    private static IEnumerable<string> FindViolations(
        SemanticModel model,
        SyntaxNode? root,
        string relativePath)
    {
        if (root is null)
        {
            yield break;
        }

        var reported = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in root.DescendantNodesAndSelf())
        {
            // Binding is the expensive part of the scan: only a written factory name can reference a factory.
            if (node is not SimpleNameSyntax
                {
                    Identifier.ValueText: MatchResultShootoutFactoryMethod or RehydrateMethod or ConfrontationTieCreateMethod
                })
            {
                continue;
            }

            if (IsMethodDefinitionSite(model, node))
            {
                continue;
            }

            var symbol = ResolveMethodSymbol(model, node);
            if (symbol is null)
            {
                continue;
            }

            var trackedKey = GetTrackedKey(symbol);
            if (trackedKey is null)
            {
                continue;
            }

            if (!AllowedPathsByTrackedSymbol.TryGetValue(trackedKey, out var value) || value.Contains(relativePath))
            {
                continue;
            }

            var line = node.SyntaxTree.GetLineSpan(node.Span).StartLinePosition.Line + 1;
            var kind = node.Kind().ToString();
            var message = $"{relativePath}:{line} {symbol.ContainingType.Name}.{symbol.Name} ({kind})";
            if (!reported.Add(message))
            {
                continue;
            }

            yield return message;
        }
    }

    private static string? GetTrackedKey(IMethodSymbol symbol)
    {
        if (symbol.ContainingType.Name == nameof(MatchResult)
            && symbol.ContainingNamespace?.ToDisplayString() == "MyClub.PlayUp.Domain.Matches"
            && symbol.Name is MatchResultShootoutFactoryMethod or RehydrateMethod)
        {
            return symbol.Name;
        }

        return symbol.ContainingType.Name == nameof(ConfrontationTiePenaltyShootoutFactory) && symbol.ContainingNamespace?.ToDisplayString() == "MyClub.PlayUp.Domain.Stages" && symbol.Name == ConfrontationTieCreateMethod ? $"{nameof(ConfrontationTiePenaltyShootoutFactory)}.{ConfrontationTieCreateMethod}" : null;
    }

    private static IMethodSymbol? ResolveMethodSymbol(SemanticModel model, SyntaxNode node) =>
        node switch
        {
            InvocationExpressionSyntax invocation => ResolveFromSymbolInfo(model.GetSymbolInfo(invocation)),
            MemberAccessExpressionSyntax memberAccess => ResolveFromSymbolInfo(model.GetSymbolInfo(memberAccess)),
            IdentifierNameSyntax identifier => ResolveFromSymbolInfo(model.GetSymbolInfo(identifier)),
            _ => null
        };

    private static IMethodSymbol? ResolveFromSymbolInfo(SymbolInfo info) =>
        info.Symbol is IMethodSymbol direct && GetTrackedKey(direct) is not null
            ? direct
            : info.CandidateSymbols.OfType<IMethodSymbol>().FirstOrDefault(s => GetTrackedKey(s) is not null);

    private static bool IsMethodDefinitionSite(SemanticModel model, SyntaxNode node)
    {
        var methodDecl = node.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (methodDecl is null)
        {
            return false;
        }

        return model.GetDeclaredSymbol(methodDecl) is { } methodSymbol
            && GetTrackedKey(methodSymbol) is not null
            && methodDecl.DescendantNodesAndSelf().Contains(node);
    }

    private static ImmutableArray<MetadataReference> BuildMetadataReferences(string repoRoot)
    {
        var references = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(MatchResult).Assembly.Location)
        };

        foreach (var referenceName in typeof(MatchResult).Assembly.GetReferencedAssemblies())
        {
            try
            {
                var loaded = Assembly.Load(referenceName);
                if (!string.IsNullOrEmpty(loaded.Location))
                {
                    references.Add(MetadataReference.CreateFromFile(loaded.Location));
                }
            }
            catch (FileNotFoundException)
            {
                // Optional dependency not on disk in test context.
            }
        }

        var trustedAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        if (!string.IsNullOrEmpty(trustedAssemblies))
        {
            references.AddRange(from path in trustedAssemblies.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) where File.Exists(path) select MetadataReference.CreateFromFile(path));
        }

        var srcRoot = Path.Combine(repoRoot, "src");
        if (!Directory.Exists(srcRoot))
        {
            return [.. references];
        }

        references.AddRange(
            from assemblyPath in Directory.EnumerateFiles(srcRoot, "*.dll", SearchOption.AllDirectories)
            where assemblyPath.Contains("/bin/", StringComparison.Ordinal) && assemblyPath.Contains("/Release/", StringComparison.Ordinal)
            select MetadataReference.CreateFromFile(assemblyPath));

        return [.. references];
    }

    private static string FindRepositoryRootFromCaller()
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
