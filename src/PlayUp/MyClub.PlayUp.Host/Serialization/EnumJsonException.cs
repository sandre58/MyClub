// -----------------------------------------------------------------------
// <copyright file="EnumJsonException.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;

namespace MyClub.PlayUp.Host.Serialization;

/// <summary>
/// JSON read failure caused by an enum value that the HTTP contract refuses.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EnumJsonException"/> class.
/// </remarks>
/// <param name="enumType">Enum type that rejected the JSON value.</param>
internal sealed class EnumJsonException(Type enumType) : JsonException($"{MessagePrefix} for {enumType.Name}.")
{
    /// <summary>
    /// Prefix kept in serializer messages so Development and Production can recognise an enum refusal.
    /// </summary>
    internal const string MessagePrefix = "Invalid enum value";

    /// <summary>
    /// Gets the enum type that rejected the JSON value.
    /// </summary>
    public Type EnumType { get; } = enumType;
}
