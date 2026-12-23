// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorPipelineMethodScanner.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

/// <summary>
/// Shared source scanner for <see cref="MyClub.PlayUp.Application.Pipeline.UseCaseExecutor"/> architecture tests.
/// </summary>
internal static class UseCaseExecutorPipelineMethodScanner
{
    public static IEnumerable<(string Name, string Body)> ExtractPublicMethods(string source)
    {
        var searchStart = 0;
        const string memberPrefix = "\n    public ";
        while (true)
        {
            var publicIndex = source.IndexOf(memberPrefix, searchStart, StringComparison.Ordinal);
            if (publicIndex < 0)
            {
                yield break;
            }

            var cursor = publicIndex + memberPrefix.Length;
            if (source.AsSpan(cursor).StartsWith("partial ", StringComparison.Ordinal) ||
                !TryParseMethod(source, cursor, out var name, out var body, out var methodEnd))
            {
                searchStart = publicIndex + 1;
                continue;
            }

            yield return (name, body);
            searchStart = methodEnd;
        }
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

    private static bool TryParseMethod(
        string source,
        int cursor,
        out string name,
        out string body,
        out int methodEnd)
    {
        name = string.Empty;
        body = string.Empty;
        methodEnd = cursor;

        if (source.AsSpan(cursor).StartsWith("async ", StringComparison.Ordinal))
        {
            cursor += "async ".Length;
        }

        cursor = SkipReturnType(source, cursor);
        cursor = SkipHorizontalWhitespace(source, cursor);
        var nameStart = cursor;
        while (cursor < source.Length && IsIdentifierChar(source[cursor]))
        {
            cursor++;
        }

        if (cursor == nameStart)
        {
            return false;
        }

        name = source[nameStart..cursor];
        cursor = SkipHorizontalWhitespace(source, cursor);
        if (cursor >= source.Length || source[cursor] != '(')
        {
            return false;
        }

        if (!TryFindMatchingDelimiter(source, cursor, '(', ')', out var afterParams))
        {
            return false;
        }

        cursor = SkipHorizontalWhitespace(source, afterParams);
        if (cursor < source.Length && source.AsSpan(cursor).StartsWith("where ", StringComparison.Ordinal))
        {
            while (cursor < source.Length && source[cursor] != '{'
                                          && !source.AsSpan(cursor).StartsWith("=>", StringComparison.Ordinal))
            {
                cursor++;
            }
        }

        cursor = SkipHorizontalWhitespace(source, cursor);
        if (cursor >= source.Length)
        {
            return false;
        }

        if (source.AsSpan(cursor).StartsWith("=>", StringComparison.Ordinal))
        {
            cursor += 2;
            if (!TryFindExpressionBodyEnd(source, cursor, out methodEnd))
            {
                return false;
            }

            body = source[cursor..methodEnd];
            methodEnd++;
            return true;
        }

        if (source[cursor] != '{') return false;
        if (!TryFindMatchingDelimiter(source, cursor, '{', '}', out methodEnd))
        {
            return false;
        }

        body = source[cursor..(methodEnd + 1)];
        methodEnd++;
        return true;
    }

    private static int SkipReturnType(string source, int cursor)
    {
        var angleDepth = 0;
        while (cursor < source.Length)
        {
            var c = source[cursor];
            if (c == '<')
            {
                angleDepth++;
            }
            else if (c == '>')
            {
                angleDepth--;
            }
            else if (angleDepth == 0 && char.IsWhiteSpace(c))
            {
                break;
            }

            cursor++;
        }

        return cursor;
    }

    private static int SkipHorizontalWhitespace(string source, int cursor)
    {
        while (cursor < source.Length && source[cursor] is ' ' or '\t')
        {
            cursor++;
        }

        if (cursor < source.Length && source[cursor] == '\r')
        {
            cursor++;
        }

        if (cursor < source.Length && source[cursor] == '\n')
        {
            cursor++;
        }

        while (cursor < source.Length && source[cursor] is ' ' or '\t')
        {
            cursor++;
        }

        return cursor;
    }

    private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static bool TryFindMatchingDelimiter(
        string source,
        int openIndex,
        char open,
        char close,
        out int closeIndex)
    {
        closeIndex = -1;
        var depth = 0;
        var inString = false;
        var verbatim = false;
        var escape = false;

        for (var i = openIndex; i < source.Length; i++)
        {
            var c = source[i];
            if (inString)
            {
                if (verbatim)
                {
                    switch (c)
                    {
                        case '"' when i + 1 < source.Length && source[i + 1] == '"':
                            i++;
                            continue;
                        case '"':
                            inString = false;
                            verbatim = false;
                            break;
                    }
                }
                else if (escape)
                {
                    escape = false;
                }
                else
                {
                    switch (c)
                    {
                        case '\\':
                            escape = true;
                            break;
                        case '"':
                            inString = false;
                            break;
                    }
                }

                continue;
            }

            switch (c)
            {
                case '@' when i + 1 < source.Length && source[i + 1] == '"':
                    verbatim = true;
                    inString = true;
                    i++;
                    continue;
                case '"':
                    inString = true;
                    continue;
                case '\'':
                    {
                        i++;
                        while (i < source.Length && source[i] != '\'')
                        {
                            if (source[i] == '\\' && i + 1 < source.Length)
                            {
                                i++;
                            }

                            i++;
                        }

                        continue;
                    }
            }

            if (c == open)
            {
                depth++;
            }
            else if (c == close)
            {
                depth--;
                if (depth != 0) continue;
                closeIndex = i;
                return true;
            }
        }

        return false;
    }

    private static bool TryFindExpressionBodyEnd(string source, int cursor, out int endIndex)
    {
        endIndex = -1;
        var depthParen = 0;
        var depthAngle = 0;
        var depthBracket = 0;
        var inString = false;
        var escape = false;

        for (var i = cursor; i < source.Length; i++)
        {
            var c = source[i];
            if (inString)
            {
                if (escape)
                {
                    escape = false;
                }
                else
                {
                    switch (c)
                    {
                        case '\\':
                            escape = true;
                            break;
                        case '"':
                            inString = false;
                            break;
                    }
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    inString = true;
                    continue;
                case '(':
                    depthParen++;
                    break;
                case ')':
                    depthParen--;
                    break;
                case '<':
                    depthAngle++;
                    break;
                case '>':
                    depthAngle--;
                    break;
                case '[':
                    depthBracket++;
                    break;
                case ']':
                    depthBracket--;
                    break;
                case ';' when depthParen == 0 && depthAngle == 0 && depthBracket == 0:
                    endIndex = i;
                    return true;
            }
        }

        return false;
    }
}
