// -----------------------------------------------------------------------
// <copyright file="ApplicationErrorCategories.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Frozen;
using System.Reflection;

namespace MyClub.PlayUp.Application;

/// <summary>
/// Category of each code declared in <see cref="ApplicationErrorCodes"/>.
/// </summary>
internal static class ApplicationErrorCategories
{
    private static readonly FrozenDictionary<string, ApplicationErrorCategory> ByCode =
        typeof(ApplicationErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (
                Code: (string)field.GetRawConstantValue()!,
                Declared: field.GetCustomAttribute<ApplicationErrorCategoryAttribute>()))
            .Where(entry => entry.Declared is not null)
            .ToFrozenDictionary(entry => entry.Code, entry => entry.Declared!.Category, StringComparer.Ordinal);

    internal static ApplicationErrorCategory? Find(string code) =>
        ByCode.TryGetValue(code, out var category) ? category : null;

    internal static ApplicationErrorCategory Of(string code) =>
        Find(code) ?? throw new InvalidOperationException($"Application error code '{code}' has no category.");
}
