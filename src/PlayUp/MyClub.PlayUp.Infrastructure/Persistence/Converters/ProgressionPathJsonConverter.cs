// -----------------------------------------------------------------------
// <copyright file="ProgressionPathJsonConverter.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Infrastructure.Persistence.Converters;

/// <summary>
/// Persists <see cref="ProgressionPath"/> with structural <c>SourcePairKey</c> only.
/// </summary>
internal sealed class ProgressionPathJsonConverter : JsonConverter<ProgressionPath>
{
    public override ProgressionPath Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;

        var outcome = JsonSerializer.Deserialize<ProgressionOutcome>(
            root.GetProperty("Outcome").GetRawText(),
            options);
        var destination = ReadProgressionDestination(root.GetProperty("Destination"), options);

        return !root.TryGetProperty("SourcePairKey", out var pairElement) || pairElement.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(pairElement.GetString()) ? throw new JsonException("ProgressionPath requires SourcePairKey.") : new ProgressionPath(pairElement.GetString()!, outcome, destination);
    }

    private static PathDestination ReadProgressionDestination(JsonElement element, JsonSerializerOptions options)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            throw new JsonException("ProgressionPath.Destination is required.");
        }

        var stageId = JsonSerializer.Deserialize<StageId>(element.GetProperty("StageId").GetRawText(), options);
        var slotKey = element.TryGetProperty("SlotKey", out var slotElement)
            ? JsonSerializer.Deserialize<string?>(slotElement.GetRawText(), options)
            : null;
        var groupId = element.TryGetProperty("GroupId", out var groupElement)
            ? JsonSerializer.Deserialize<GroupId?>(groupElement.GetRawText(), options)
            : null;
        var form = element.TryGetProperty("Form", out var formElement)
            && JsonSerializer.Deserialize<bool>(formElement.GetRawText(), options);
        return new PathDestination(stageId, slotKey, groupId, form, RuleKind.Progression);
    }

    public override void Write(
        Utf8JsonWriter writer,
        ProgressionPath value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("SourcePairKey", value.SourcePairKey);
        writer.WritePropertyName("Outcome");
        JsonSerializer.Serialize(writer, value.Outcome, options);
        writer.WritePropertyName("Destination");
        JsonSerializer.Serialize(writer, value.Destination, options);
        writer.WriteEndObject();
    }
}
