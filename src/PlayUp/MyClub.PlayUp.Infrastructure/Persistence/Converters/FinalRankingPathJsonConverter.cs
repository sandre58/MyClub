// -----------------------------------------------------------------------
// <copyright file="FinalRankingPathJsonConverter.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Infrastructure.Persistence.Converters;

/// <summary>
/// Persists <see cref="FinalRankingPath"/> with structural <c>SourcePairKey</c> only.
/// </summary>
internal sealed class FinalRankingPathJsonConverter : JsonConverter<FinalRankingPath>
{
    public override FinalRankingPath Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;

        var outcome = JsonSerializer.Deserialize<ProgressionOutcome>(
            root.GetProperty("Outcome").GetRawText(),
            options);
        var rank = root.GetProperty("Rank").GetInt32();

        return !root.TryGetProperty("SourcePairKey", out var pairElement) || pairElement.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(pairElement.GetString()) ? throw new JsonException("FinalRankingPath requires SourcePairKey.") : new FinalRankingPath(pairElement.GetString()!, outcome, rank);
    }

    public override void Write(
        Utf8JsonWriter writer,
        FinalRankingPath value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("SourcePairKey", value.SourcePairKey);
        writer.WritePropertyName("Outcome");
        JsonSerializer.Serialize(writer, value.Outcome, options);
        writer.WriteNumber("Rank", value.Rank);
        writer.WriteEndObject();
    }
}
