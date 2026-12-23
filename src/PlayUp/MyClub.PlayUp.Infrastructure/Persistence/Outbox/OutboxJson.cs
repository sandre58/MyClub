// -----------------------------------------------------------------------
// <copyright file="OutboxJson.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;

namespace MyClub.PlayUp.Infrastructure.Persistence.Outbox;

/// <summary>
/// JSON serialization for frozen v1 outbox payloads.
/// </summary>
internal static class OutboxJson
{
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    internal static string Serialize(object payload) =>
        JsonSerializer.Serialize(payload, payload.GetType(), Options);
}
