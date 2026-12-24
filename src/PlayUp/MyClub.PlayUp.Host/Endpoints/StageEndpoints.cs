// -----------------------------------------------------------------------
// <copyright file="StageEndpoints.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace MyClub.PlayUp.Host.Endpoints;

/// <summary>
/// Stage route registration. Split across partials by theme.
/// </summary>
internal static partial class StageEndpoints
{
    public static IEndpointRouteBuilder MapStageEndpoints(this IEndpointRouteBuilder app)
    {
        MapStageStructureEndpoints(app);
        MapStageRuleEndpoints(app);
        MapStageReadAndLifecycleEndpoints(app);
        MapStageResolutionEndpoints(app);
        MapStageDrawAndScheduleEndpoints(app);
        return app;
    }
}
