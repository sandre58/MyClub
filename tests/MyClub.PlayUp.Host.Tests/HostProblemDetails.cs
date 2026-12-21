// -----------------------------------------------------------------------
// <copyright file="HostProblemDetails.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Helpers for RFC 7807 problem responses returned by the Host.
/// </summary>
internal static class HostProblemDetails
{
    /// <summary>
    /// Reads the application error <c>code</c> extension from a problem-details HTTP response.
    /// </summary>
    public static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        if (response.Content.Headers.ContentLength == 0)
        {
            return null;
        }

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        return ReadExtension(problem, "code");
    }

    /// <summary>
    /// Reads a string extension value from problem details.
    /// </summary>
    public static string? ReadExtension(ProblemDetails? problem, string name)
    {
        if (problem is null || !problem.Extensions.TryGetValue(name, out var raw) || raw is null)
        {
            return null;
        }

        return ReadExtensionValue(raw);
    }

    private static string? ReadExtensionValue(object raw) =>
        raw switch
        {
            string text => text,
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            _ => raw.ToString()
        };
}
