// -----------------------------------------------------------------------
// <copyright file="RequestEnumJsonConverterFactory.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Host.Serialization;

/// <summary>
/// Converts every HTTP enum as a member-name string. Integers, numeric strings, and comma lists are refused.
/// </summary>
internal sealed class RequestEnumJsonConverterFactory : JsonConverterFactory
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        var enumType = Nullable.GetUnderlyingType(typeToConvert) ?? typeToConvert;
        return enumType.IsEnum;
    }

    /// <inheritdoc />
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var underlying = Nullable.GetUnderlyingType(typeToConvert);
        if (underlying is not null)
        {
            return (JsonConverter)Activator.CreateInstance(
                typeof(NullableRequestEnumJsonConverter<>).MakeGenericType(underlying))!;
        }

        return (JsonConverter)Activator.CreateInstance(
            typeof(RequestEnumJsonConverter<>).MakeGenericType(typeToConvert))!;
    }

    private sealed class RequestEnumJsonConverter<TEnum> : JsonConverter<TEnum>
        where TEnum : struct, Enum
    {
        /// <inheritdoc />
        public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                throw new JsonException($"The JSON value could not be converted to {typeof(TEnum).Name}.");
            }

            return RequestEnumReader.Read<TEnum>(ref reader);
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }

    private sealed class NullableRequestEnumJsonConverter<TEnum> : JsonConverter<TEnum?>
        where TEnum : struct, Enum
    {
        /// <inheritdoc />
        public override TEnum? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return null;
            }

            var allowEmpty = RequestEnumReader.AllowsBlankIntentDefault(typeof(TEnum));
            var emptyDefault = allowEmpty ? (TEnum)(object)DrawInputsIntent.Default : default;
            return RequestEnumReader.Read(ref reader, allowEmpty, emptyDefault);
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, TEnum? value, JsonSerializerOptions options)
        {
            if (value is null)
            {
                writer.WriteNullValue();
                return;
            }

            writer.WriteStringValue(value.Value.ToString());
        }
    }
}
