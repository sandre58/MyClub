// -----------------------------------------------------------------------
// <copyright file="StructureMatchGenerationFormatJsonConverter.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Host.Serialization;

/// <summary>
/// Structure-body converter: a blank <c>matchGenerationFormat</c> means <see cref="MatchGenerationFormat.SingleRoundRobin"/>.
/// </summary>
internal sealed class StructureMatchGenerationFormatJsonConverter : JsonConverter<MatchGenerationFormat?>
{
    /// <inheritdoc />
    public override MatchGenerationFormat? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        return RequestEnumReader.Read(
            ref reader,
            allowEmptyAsDefault: true,
            emptyDefault: MatchGenerationFormat.SingleRoundRobin);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, MatchGenerationFormat? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(value.Value.ToString());
    }
}
