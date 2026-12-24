// -----------------------------------------------------------------------
// <copyright file="StageEndpoints.Helpers.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Mapping;

namespace MyClub.PlayUp.Host.Endpoints;

/// <content>
/// Shared request parsing and validation helpers for stage routes.
/// </content>
internal static partial class StageEndpoints
{
    private static SlotKey ToSlotKey(string slotKey) =>
        RequestedRuleValue.Build(() => SlotKey.Create(slotKey));

    private static TieFormat MapTieFormatRequest(ReplaceStageDefaultTieFormatRequest request) =>
        StructureRequestMapper.ToTieFormat(
            request.NumberOfLegs,
            request.HasAwayGoalsRule,
            request.HasExtraTimeRule,
            request.HasPenaltyShootoutRule);

    private static TieFormat MapTieFormatRequest(ApplyStageTieFormatRoundEditRequest request) =>
        StructureRequestMapper.ToTieFormat(
            request.NumberOfLegs,
            request.HasAwayGoalsRule,
            request.HasExtraTimeRule,
            request.HasPenaltyShootoutRule);

    private static ApplicationFailureException InvalidRequestBody() =>
        new("The request body is missing values or carries invalid ones.", ApplicationErrorCodes.InvalidStructureIntent);

    private static bool HasBody(HttpRequest httpRequest) =>
        httpRequest.HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true;

    private static async Task<AssignEntryToSlotRequest> ReadAssignEntryToSlotRequestAsync(
        HttpRequest httpRequest,
        CancellationToken cancellationToken)
    {
        var options = httpRequest.HttpContext.RequestServices
            .GetRequiredService<IOptions<JsonOptions>>()
            .Value
            .SerializerOptions;
        try
        {
            // Without a body there is no Content-Type to require, and ReadFromJsonAsync would throw on its absence.
            var request = HasBody(httpRequest)
                ? await httpRequest
                    .ReadFromJsonAsync<AssignEntryToSlotRequest>(options, cancellationToken)
                    .ConfigureAwait(false)
                : null;
            return request ?? throw new ApplicationFailureException(
                "Slot assignment requires entryId and expectedEntryId.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }
        catch (JsonException)
        {
            throw new ApplicationFailureException(
                "Slot assignment requires entryId and expectedEntryId.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }
    }
}
