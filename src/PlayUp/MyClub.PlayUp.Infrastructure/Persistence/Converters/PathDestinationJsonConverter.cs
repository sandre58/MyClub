// -----------------------------------------------------------------------
// <copyright file="PathDestinationJsonConverter.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Infrastructure.Persistence.Converters;

/// <summary>
/// Persists a qualification <see cref="PathDestination"/>. Keeps the Domain type free of
/// System.Text.Json: the constructor used for reading is chosen here, not by an attribute on the Domain type.
/// The written shape is unchanged (null <c>SlotKey</c> and <c>GroupId</c> are omitted).
/// </summary>
internal sealed class PathDestinationJsonConverter : JsonConverter<PathDestination>
{
    public override PathDestination Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var element = document.RootElement;

        if (element.ValueKind == JsonValueKind.Null)
        {
            throw new JsonException("PathDestination is required.");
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

        return new PathDestination(stageId, slotKey, groupId, form, RuleKind.Qualification);
    }

    public override void Write(
        Utf8JsonWriter writer,
        PathDestination value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("StageId");
        JsonSerializer.Serialize(writer, value.StageId, options);
        if (value.SlotKey is not null)
        {
            writer.WriteString("SlotKey", value.SlotKey);
        }

        if (value.GroupId is { } groupId)
        {
            writer.WritePropertyName("GroupId");
            JsonSerializer.Serialize(writer, groupId, options);
        }

        writer.WriteBoolean("Form", value.Form);
        writer.WriteBoolean("TargetsPopulation", value.TargetsPopulation);
        writer.WriteBoolean("TargetsForm", value.TargetsForm);
        writer.WriteBoolean("TargetsSlot", value.TargetsSlot);
        writer.WriteBoolean("TargetsGroup", value.TargetsGroup);
        writer.WriteEndObject();
    }
}
