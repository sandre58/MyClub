// -----------------------------------------------------------------------
// <copyright file="RequestContractMembersTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using System.Text.Json.Serialization;
using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Every member of a request body is required or declares a default value. Without either, JSON binding reads an
/// omitted member as the default of its type.
/// </summary>
public sealed class RequestContractMembersTests
{
    /// <summary>
    /// Members without a declared default that may be omitted: absent and null have the same documented meaning,
    /// or the endpoint refuses both with a documented code.
    /// </summary>
    private static readonly string[] OptionalMembersWithoutDefault =
    [
        "AddCompetitionStageRequest.Name",
        "AssignEntriesToGroupRequest.EntryIds",
        "CascadeReplaceConfirmRequest.GroupId",
        "CascadeReplaceConfirmRequest.SlotKey",
        "CascadeReplacePreviewRequest.GroupId",
        "CascadeReplacePreviewRequest.SlotKey",
        "DefinitiveResolutionReleaseConfirmRequest.DestinationStageId",
        "DefinitiveResolutionReleaseConfirmRequest.Places",
        "DefinitiveResolutionReleaseConfirmRequest.VersionToken",
        "DefinitiveResolutionReleasePlaceRequest.GroupId",
        "DefinitiveResolutionReleasePlaceRequest.SlotKey",
        "DefinitiveResolutionReleasePreviewRequest.DestinationStageId",
        "DeletedSourceDefinitiveReleaseConfirmRequest.Places",
        "DeletedSourceDefinitiveReleaseConfirmRequest.VersionToken",
        "GenerateScheduleRequest.TimeZoneId",
        "InsertCompetitionStageRequest.Name",
        "InsertCompetitionStageRequest.Position",
        "ProgressionIntentRequest.IntentId",
        "ReplaceEntryInGroupRequest.ReplacementEntryId",
        "ReplaceStageMatchGenerationFormatRequest.Format",
        "ReplaceStageStandingRulesRequest.RankingCriteria",
        "ResolutionReleaseConfirmRequest.GroupId",
        "ResolutionReleaseConfirmRequest.SlotKey",
        "ResolutionReleasePreviewRequest.GroupId",
        "ResolutionReleasePreviewRequest.SlotKey",
        "SetCompetitionStageOrderRequest.StageIds",
        "SetGroupEntriesRequest.EntryIds",
        "SetGroupEntriesRequest.ExpectedEntryIds"
    ];

    [Fact]
    public void Every_request_member_is_required_or_has_a_declared_default()
    {
        var types = ReadRequestTypes();
        types.Should().Contain([typeof(FinishMatchRequest), typeof(ScheduleAssignmentDto)]);

        var undeclared = types
            .SelectMany(type => type.GetConstructors().Single().GetParameters()
                .Where(parameter => !parameter.HasDefaultValue
                                    && type.GetProperty(parameter.Name!)!.GetCustomAttribute<JsonRequiredAttribute>() is null)
                .Select(parameter => $"{type.Name}.{parameter.Name}"));

        undeclared.Should().BeEquivalentTo(OptionalMembersWithoutDefault);
    }

    private static HashSet<Type> ReadRequestTypes()
    {
        var pending = new Queue<Type>(typeof(FinishMatchRequest).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(FinishMatchRequest).Namespace
                           && type.Name.EndsWith("Request", StringComparison.Ordinal)));
        var types = new HashSet<Type>();
        while (pending.TryDequeue(out var type))
        {
            if (!types.Add(type))
            {
                continue;
            }

            foreach (var parameter in type.GetConstructors().Single().GetParameters())
            {
                var member = parameter.ParameterType;
                var element = member.IsGenericType ? member.GetGenericArguments()[0] : member;
                if (element is { IsClass: true, Namespace: { } name } && name.StartsWith("MyClub.", StringComparison.Ordinal))
                {
                    pending.Enqueue(element);
                }
            }
        }

        return types;
    }
}
