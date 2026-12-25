// -----------------------------------------------------------------------
// <copyright file="ApiRoutes.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Host.Hosting;

/// <summary>
/// Root of the HTTP API. Every other path is left to the web client, apart from the health probes.
/// </summary>
internal static class ApiRoutes
{
    internal const string Prefix = "/api";
}
