// -----------------------------------------------------------------------
// <copyright file="OutboxEventContractTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

public sealed class OutboxEventContractTests
{
    private static readonly HashSet<string> ExcludedEventFields =
    [
        with(StringComparer.Ordinal),
        "CompetitionCreated.Name",
        "CompetitionRenamed.Name",
        "CompetitionPresentationUpdated.ShortName",
        "StageCreated.Name",
        "CompetitionEntryRenamed.DisplayName",
        "CompetitionDeclaredMemberRenamed.DisplayName",
        "StagePenaltyAdded.Reason"
    ];

    [Fact]
    public void Registry_logical_names_match_frozen_v1_contract()
    {
        var actualByTypeName = OutboxEventRegistry.EventTypes
            .ToDictionary(static pair => pair.Key.Name, static pair => pair.Value, StringComparer.Ordinal);

        actualByTypeName.Should().BeEquivalentTo(OutboxFrozenLogicalNamesV1.EventNameByDomainTypeName);
        OutboxEventRegistry.EventTypes.Values
            .Should()
            .BeEquivalentTo(OutboxFrozenLogicalNamesV1.AllLogicalNames);
    }

    [Fact]
    public void Registry_maps_every_domain_event_to_a_unique_v1_name()
    {
        var domainEvents = typeof(IDomainEvent).Assembly
            .GetTypes()
            .Where(static type => type is { IsClass: true, IsAbstract: false } && typeof(IDomainEvent).IsAssignableFrom(type))
            .OrderBy(static type => type.Name, StringComparer.Ordinal)
            .ToArray();

        domainEvents.Should().HaveCount(78);
        OutboxEventRegistry.EventTypes.Should().HaveCount(78);
        OutboxEventRegistry.EventTypes.Keys.Should().BeEquivalentTo(domainEvents);
        OutboxEventRegistry.EventTypes.Values.Should().OnlyHaveUniqueItems();
        OutboxEventRegistry.EventTypes.Values.Should().OnlyContain(static name =>
            name.StartsWith("playup.", StringComparison.Ordinal) && name.EndsWith(".v1", StringComparison.Ordinal));

        var clock = new FakeClock(new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero));
        foreach (var (eventType, logicalName) in OutboxEventRegistry.EventTypes)
        {
            var mapped = OutboxEventRegistry.Map(CreateDomainEvent(eventType, clock));
            mapped.EventType.Should().Be(logicalName);
            mapped.Payload.GetType().Name.Should().Be(eventType.Name + "V1");
        }
    }

    [Fact]
    public void Payload_dtos_omit_excluded_free_text_fields_and_keep_remaining_properties()
    {
        foreach (var (eventType, logicalName) in OutboxEventRegistry.EventTypes)
        {
            var payloadType = typeof(OutboxEventRegistry).Assembly
                .GetTypes()
                .Single(type => type.Name == eventType.Name + "V1");

            var eventProperties = eventType
                .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(static property => property.Name != nameof(IDomainEvent.OccurredOn))
                .ToArray();

            foreach (var property in eventProperties)
            {
                var key = eventType.Name + "." + property.Name;
                var payloadProperty = payloadType.GetProperty(property.Name);
                if (ExcludedEventFields.Contains(key))
                {
                    payloadProperty.Should().BeNull($"{key} is excluded from v1 payloads");
                    continue;
                }

                payloadProperty.Should().NotBeNull($"{logicalName} must keep {property.Name}");
            }

            var json = JsonSerializer.Serialize(
                Activator.CreateInstance(payloadType, CreateDummyArguments(payloadType)),
                payloadType,
                OutboxJson.Options);
            json.Should().NotBeNull();
            foreach (var excluded in OutboxEventRegistry.ExcludedFreeTextFields)
            {
                json.Should().NotContain($"\"{char.ToLowerInvariant(excluded[0]) + excluded[1..]}\"");
            }

            if (eventType.Name == "StageSlotOccupantChanged")
            {
                json.Should().Contain("slotKey");
            }
        }
    }

    [Fact]
    public void Map_throws_for_unmapped_domain_event()
    {
        var act = () => OutboxEventRegistry.Map(new UnmappedDomainEvent());
        act.Should().Throw<InvalidOperationException>().WithMessage("*No outbox v1 mapping*");
    }

    private static IDomainEvent CreateDomainEvent(Type eventType, IClock clock)
    {
        var constructor = eventType.GetConstructors().Single();
        var arguments = constructor.GetParameters()
            .Select(parameter => DummyEventArgument(parameter.ParameterType, clock))
            .ToArray();
        return (IDomainEvent)constructor.Invoke(arguments);
    }

    private static object? DummyEventArgument(Type type, IClock clock)
    {
        while (true)
        {
            if (type == typeof(IClock))
            {
                return clock;
            }

            if (type == typeof(string))
            {
                return "A";
            }

            if (type == typeof(Score))
            {
                return new Score(1, 0);
            }

            if (type == typeof(RunningScore))
            {
                return new RunningScore(1, 0);
            }

            if (type == typeof(MatchResult))
            {
                return new MatchResult(ResultType.Played, new Score(1, 0));
            }

            if (type == typeof(IReadOnlyList<StageId>))
            {
                return new[] { StageId.New() };
            }

            if (type == typeof(Guid) || type == typeof(Guid?))
            {
                return Guid.CreateVersion7();
            }

            var newFactory = type.GetMethod("New", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes);
            if (newFactory is not null)
            {
                return newFactory.Invoke(null, null);
            }

            var underlying = Nullable.GetUnderlyingType(type);
            if (underlying is null) return type.IsEnum ? Enum.GetValues(type).GetValue(0) : DummyValue(type);
            type = underlying;
        }
    }

    private static object?[] CreateDummyArguments(Type payloadType)
    {
        var constructor = payloadType.GetConstructors().Single();
        return [.. constructor.GetParameters().Select(static parameter => DummyValue(parameter.ParameterType))];
    }

    private static object? DummyValue(Type type)
    {
        if (type == typeof(string))
        {
            return "x";
        }

        if (type == typeof(int) || type == typeof(int?))
        {
            return 1;
        }

        if (type == typeof(bool))
        {
            return false;
        }

        if (type == typeof(DateTimeOffset) || type == typeof(DateTimeOffset?))
        {
            return new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero);
        }

        if (type == typeof(IReadOnlyList<string>))
        {
            return Array.Empty<string>();
        }

        if (type == typeof(OutboxScoreV1) || Nullable.GetUnderlyingType(type) == typeof(OutboxScoreV1))
        {
            return new OutboxScoreV1(1, 0);
        }

        if (type == typeof(OutboxMatchResultV1))
        {
            return new OutboxMatchResultV1("Played", new OutboxScoreV1(1, 0), false, null, false);
        }

        return !type.IsValueType || Nullable.GetUnderlyingType(type) is not null
            ? null
            : throw new InvalidOperationException($"No dummy value for {type.FullName}.");
    }

    private sealed record UnmappedDomainEvent : IDomainEvent
    {
        public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
    }
}
