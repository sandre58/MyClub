// -----------------------------------------------------------------------
// <copyright file="HostRegulationHttpHelpers.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net.Http.Json;
using MyClub.PlayUp.Application.Reads;

namespace MyClub.PlayUp.Host.Tests.Support;

internal static class HostRegulationHttpHelpers
{
    public static async Task<string> ReadRegulationVersionAsync(HttpClient client, Guid competitionId)
    {
        var view = await client.GetFromJsonAsync<StructureViewDto>(
            $"/api/competitions/{competitionId}/structure",
            HostJson.Options);
        return view!.Regulation.Version;
    }
}
