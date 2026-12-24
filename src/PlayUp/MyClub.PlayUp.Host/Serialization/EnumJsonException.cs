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
internal sealed class EnumJsonException : JsonException
{
    /// <summary>
    /// Prefix kept in serializer messages so Development and Production can recognise an enum refusal.
    /// </summary>
    internal const string MessagePrefix = "Invalid enum value";

    /// <summary>
    /// Initializes a new instance of the <see cref="EnumJsonException"/> class.
    /// </summary>
    /// <param name="enumType">Enum type that rejected the JSON value.</param>
    public EnumJsonException(Type enumType)
        : base($"{MessagePrefix} for {enumType.Name}.")
    {
        EnumType = enumType;
    }

    /// <summary>
    /// Gets the enum type that rejected the JSON value.
    /// </summary>
    public Type EnumType { get; }
}
