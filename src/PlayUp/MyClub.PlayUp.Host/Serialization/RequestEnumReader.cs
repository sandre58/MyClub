// -----------------------------------------------------------------------
// <copyright file="RequestEnumReader.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Host.Serialization;

/// <summary>
/// Reads HTTP enum values as member names: trims spaces, refuses numbers and comma lists.
/// </summary>
internal static class RequestEnumReader
{
    /// <summary>
    /// Reads a non-empty enum member name.
    /// </summary>
    /// <typeparam name="TEnum">Enum type.</typeparam>
    /// <param name="reader">JSON reader positioned on the value.</param>
    /// <returns>The parsed member.</returns>
    public static TEnum Read<TEnum>(ref Utf8JsonReader reader)
        where TEnum : struct, Enum =>
        Read<TEnum>(ref reader, allowEmptyAsDefault: false, emptyDefault: default);

    /// <summary>
    /// Reads an enum member name, optionally mapping an empty or blank string to a default.
    /// </summary>
    /// <typeparam name="TEnum">Enum type.</typeparam>
    /// <param name="reader">JSON reader positioned on the value.</param>
    /// <param name="allowEmptyAsDefault">Whether a blank string maps to <paramref name="emptyDefault"/>.</param>
    /// <param name="emptyDefault">Value used when a blank string is allowed.</param>
    /// <returns>The parsed member.</returns>
    public static TEnum Read<TEnum>(ref Utf8JsonReader reader, bool allowEmptyAsDefault, TEnum emptyDefault)
        where TEnum : struct, Enum
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new EnumJsonException(typeof(TEnum));
        }

        var token = reader.GetString()?.Trim() ?? string.Empty;
        if (token.Length == 0)
        {
            return allowEmptyAsDefault ? emptyDefault : throw new EnumJsonException(typeof(TEnum));
        }

        if (token.Contains(',', StringComparison.Ordinal) || IsIntegerToken(token))
        {
            throw new EnumJsonException(typeof(TEnum));
        }

        foreach (var name in Enum.GetNames<TEnum>())
        {
            if (name.Equals(token, StringComparison.OrdinalIgnoreCase))
            {
                return Enum.Parse<TEnum>(name);
            }
        }

        throw new EnumJsonException(typeof(TEnum));
    }

    /// <summary>
    /// Whether a blank <see cref="DrawInputsIntent"/> string maps to <see cref="DrawInputsIntent.Default"/>.
    /// </summary>
    /// <param name="enumType">Enum type being read.</param>
    /// <returns><see langword="true"/> for <see cref="DrawInputsIntent"/>.</returns>
    public static bool AllowsBlankIntentDefault(Type enumType) => enumType == typeof(DrawInputsIntent);

    private static bool IsIntegerToken(string token)
    {
        var start = token[0] is '+' or '-' ? 1 : 0;
        if (start == token.Length)
        {
            return false;
        }

        for (var index = start; index < token.Length; index++)
        {
            if (!char.IsAsciiDigit(token[index]))
            {
                return false;
            }
        }

        return true;
    }
}
