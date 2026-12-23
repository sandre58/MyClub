// -----------------------------------------------------------------------
// <copyright file="ScheduleGeneratorSearchBudgetTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using Xunit;
using static MyClub.PlayUp.Domain.Tests.Scheduling.SchedulingTestHelpers;

namespace MyClub.PlayUp.Domain.Tests.Scheduling;

public sealed class ScheduleGeneratorSearchBudgetTests
{
    private const int WeekMinutes = 7 * 24 * 60;

    [Fact]
    public void Unsolvable_week_with_thirty_identical_targets_returns_no_solution_within_a_small_budget()
    {
        // 4 resources × one 10-hour window × 90-minute matches = 24 slots for 30 targets.
        var request = WeekRequest(targetCount: 30, availabilityMinutes: 600, budget: new SearchBudget(200_000));

        var result = ScheduleGenerator.Generate(request);

        result.Outcome.Should().Be(SchedulingOutcome.NoSolution);
    }

    [Fact]
    public void Unsolvable_week_with_thirty_identical_targets_and_fixed_placement_returns_no_solution_within_a_small_budget()
    {
        // 4 × 12-hour windows hold 32 matches of 90 minutes. A Fixed placement at +45 minutes leaves room for only
        // 6 on the first resource, so 30 fit in total and 31 targets cannot.
        var fixedId = MatchId.New();
        var resources = ResourceIds(4);
        var fixedStart = H0.AddMinutes(45);
        var request = WeekRequest(
            targetCount: 31,
            availabilityMinutes: 720,
            budget: new SearchBudget(200_000),
            resources: resources,
            fixedMatch: (fixedId, resources[0], fixedStart));

        var result = ScheduleGenerator.Generate(request);

        result.Outcome.Should().Be(SchedulingOutcome.NoSolution);
    }

    [Fact]
    public void Solvable_week_with_thirty_identical_targets_fills_resources_in_exploration_order()
    {
        // 4 resources × one 12-hour window × 90-minute matches = 32 slots for 30 targets.
        var resources = ResourceIds(4);
        var request = WeekRequest(targetCount: 30, availabilityMinutes: 720, budget: new SearchBudget(200_000), resources: resources);

        var result = ScheduleGenerator.Generate(request);

        result.Outcome.Should().Be(SchedulingOutcome.Success);
        var byMatch = result.Schedule!.Assignments.ToDictionary(a => a.MatchId);
        for (var index = 0; index < request.TargetMatchIds.Count; index++)
        {
            var assignment = byMatch[request.TargetMatchIds[index]];
            assignment.ResourceId.Should().Be(resources[index / 8]);
            assignment.Start.Should().Be(H0.AddMinutes((index % 8) * 90));
        }
    }

    [Fact]
    public void Exhausting_the_budget_returns_search_limit_reached_instead_of_no_solution()
    {
        var request = PairwiseSeparatedRequest(targetCount: 7, slots: 6, budget: new SearchBudget(50));

        var result = ScheduleGenerator.Generate(request);

        result.Outcome.Should().Be(SchedulingOutcome.SearchLimitReached);
        result.IsSearchLimitReached.Should().BeTrue();
        result.IsNoSolution.Should().BeFalse();
        result.IsSuccess.Should().BeFalse();
        result.Schedule.Should().BeNull();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Same_request_without_budget_explores_the_whole_space_and_returns_no_solution()
    {
        var request = PairwiseSeparatedRequest(targetCount: 7, slots: 6, budget: null);

        var result = ScheduleGenerator.Generate(request);

        result.Outcome.Should().Be(SchedulingOutcome.NoSolution);
    }

    [Fact]
    public void Budget_large_enough_does_not_change_the_returned_schedule()
    {
        var bounded = PairwiseSeparatedRequest(targetCount: 6, slots: 6, budget: new SearchBudget(1_000_000));
        var unbounded = new SchedulingRequest(
            bounded.Horizon,
            bounded.TimeGranularity,
            bounded.TimeZoneId,
            bounded.Matches,
            bounded.Resources,
            bounded.Existing,
            bounded.TargetMatchIds,
            minimumSeparations: bounded.MinimumSeparations);

        var withBudget = ScheduleGenerator.Generate(bounded);
        var withoutBudget = ScheduleGenerator.Generate(unbounded);

        withBudget.Outcome.Should().Be(SchedulingOutcome.Success);
        withBudget.Schedule!.Assignments.Should().Equal(withoutBudget.Schedule!.Assignments);
    }

    [Fact]
    public void Cancelled_token_stops_generation()
    {
        var request = WeekRequest(targetCount: 30, availabilityMinutes: 600, budget: null);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var act = () => ScheduleGenerator.Generate(request, cancellation.Token);

        act.Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void Invalid_request_takes_precedence_over_budget()
    {
        var matchId = MatchId.New();
        var request = new SchedulingRequest(
            HorizonMinutes(240),
            Granularity(),
            "UTC",
            [Match(matchId, allowedStartWindows: [])],
            [Resource(ResourceId.New())],
            Schedule.Empty,
            [matchId],
            searchBudget: new SearchBudget(1));

        var result = ScheduleGenerator.Generate(request);

        result.Outcome.Should().Be(SchedulingOutcome.InvalidRequest);
        result.IsInvalidRequest.Should().BeTrue();
    }

    public static TheoryData<long> NonPositiveSearchBudgetSteps => [0L, -1L];

    [Theory]
    [MemberData(nameof(NonPositiveSearchBudgetSteps))]
    public void Search_budget_rejects_non_positive_steps(long maxSteps)
    {
        var act = () => new SearchBudget(maxSteps);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(SchedulingErrorCodes.SearchBudgetInvalid);
    }

    [Fact]
    public void Pruned_search_returns_the_same_first_schedule_as_a_plain_exhaustive_search()
    {
        for (var seed = 0; seed < 400; seed++)
        {
            var request = RandomRequest(new SeededSequence(seed));

            var result = ScheduleGenerator.Generate(request);
            var expected = ReferenceScheduleSearch.FirstSchedule(request);

            if (expected is null)
            {
                result.Outcome.Should().Be(SchedulingOutcome.NoSolution, $"seed {seed} has no schedule");
            }
            else
            {
                result.Outcome.Should().Be(SchedulingOutcome.Success, $"seed {seed} has a schedule");
                result.Schedule!.Assignments.Select(a => (a.MatchId, a.ResourceId, a.Start.UtcDateTime, a.Start.Offset))
                    .Should().Equal(
                        expected.Assignments.Select(a => (a.MatchId, a.ResourceId, a.Start.UtcDateTime, a.Start.Offset)),
                        $"seed {seed} must return the first schedule, offsets included");
            }
        }
    }

    [Fact]
    public void Pruned_search_with_participants_returns_the_same_first_schedule_as_a_plain_exhaustive_search()
    {
        for (var seed = 0; seed < 400; seed++)
        {
            var request = RandomRequest(new SeededSequence(seed), withParticipants: true);

            var result = ScheduleGenerator.Generate(request);

            // Random SameStart links can join two Fixed matches with different starts; the oracle needs valid requests.
            if (result.IsInvalidRequest)
            {
                continue;
            }

            var expected = ReferenceScheduleSearch.FirstSchedule(request);
            if (expected is null)
            {
                result.Outcome.Should().Be(SchedulingOutcome.NoSolution, $"seed {seed} has no schedule");
            }
            else
            {
                result.Outcome.Should().Be(SchedulingOutcome.Success, $"seed {seed} has a schedule");
                result.Schedule!.Assignments.Should().Equal(expected.Assignments, $"seed {seed} must return the first schedule");
            }
        }
    }

    [Fact]
    public void Unsolvable_round_robin_with_known_entries_returns_no_solution_within_a_small_budget()
    {
        // Four entries play each other once: 6 matches of 60 minutes, one resource, 5 hours on a 5-minute grid.
        var entries = Enumerable.Range(0, 4).Select(_ => EntryId.New()).ToArray();
        var matches = (
            from i in Enumerable.Range(0, entries.Length)
            from j in Enumerable.Range(i + 1, entries.Length - i - 1)
            select Match(
                MatchId.New(),
                home: ScheduledParticipantRef.Known(entries[i]),
                away: ScheduledParticipantRef.Known(entries[j]))).ToArray();
        var request = new SchedulingRequest(
            HorizonMinutes(300),
            Granularity(5),
            "UTC",
            matches,
            [Resource(ResourceId.New(), H0, 300)],
            Schedule.Empty,
            [.. matches.Select(m => m.MatchId)],
            searchBudget: new SearchBudget(200_000));

        var result = ScheduleGenerator.Generate(request);

        result.Outcome.Should().Be(SchedulingOutcome.NoSolution);
    }

    [Fact]
    public void Budgeted_search_either_stops_or_returns_the_same_result_as_a_plain_exhaustive_search()
    {
        for (var seed = 0; seed < 400; seed++)
        {
            var request = RandomRequest(new SeededSequence(seed), new SearchBudget(40));

            var result = ScheduleGenerator.Generate(request);
            var expected = ReferenceScheduleSearch.FirstSchedule(request);

            if (result.IsSearchLimitReached)
            {
                continue;
            }

            if (expected is null)
            {
                result.Outcome.Should().Be(SchedulingOutcome.NoSolution, $"seed {seed} has no schedule");
            }
            else
            {
                result.Schedule!.Assignments.Should().Equal(expected.Assignments, $"seed {seed} must return the first schedule");
            }
        }
    }

    [Fact]
    public void Single_targets_do_not_spend_the_budget_on_capacity_checks()
    {
        // A Fixed match blocks the first 50 of 60 days; ten targets with distinct durations each scan past it once
        // (about 14,400 rejected starts each), so the plain search needs about 144,000 steps.
        var resource = ResourceId.New();
        var fixedId = MatchId.New();
        var targets = Enumerable.Range(0, 10).Select(_ => MatchId.New()).ToArray();
        var request = new SchedulingRequest(
            HorizonMinutes(60 * 24 * 60),
            Granularity(5),
            "UTC",
            [Match(fixedId, durationMinutes: 50 * 24 * 60), .. targets.Select((id, i) => Match(id, durationMinutes: 10 + (5 * i)))],
            [Resource(resource, H0, 60 * 24 * 60)],
            ScheduleOf(Assignment(fixedId, resource, H0)),
            targets,
            searchBudget: new SearchBudget(200_000));

        var result = ScheduleGenerator.Generate(request);

        result.Outcome.Should().Be(SchedulingOutcome.Success);
    }

    [Fact]
    public void Grouped_targets_keep_their_own_imposed_start_offset()
    {
        var utcMatch = MatchId.New();
        var parisMatch = MatchId.New();
        var instant = H0.AddHours(1);
        var paris = instant.ToOffset(TimeSpan.FromHours(2));
        var request = Request(
            [Match(utcMatch, imposedStart: instant), Match(parisMatch, imposedStart: paris)],
            [Resource(ResourceId.New()), Resource(ResourceId.New())],
            [utcMatch, parisMatch]);

        var result = ScheduleGenerator.Generate(request);

        result.IsSuccess.Should().BeTrue();
        var byMatch = result.Schedule!.Assignments.ToDictionary(a => a.MatchId);
        byMatch[utcMatch].Start.Offset.Should().Be(TimeSpan.Zero);
        byMatch[parisMatch].Start.Offset.Should().Be(TimeSpan.FromHours(2));
        byMatch[parisMatch].Start.Should().Be(instant);
    }

    private static ResourceId[] ResourceIds(int count) => [.. Enumerable.Range(0, count).Select(_ => ResourceId.New())];

    private static SchedulingRequest WeekRequest(
        int targetCount,
        int availabilityMinutes,
        SearchBudget? budget,
        ResourceId[]? resources = null,
        (MatchId Id, ResourceId Resource, DateTimeOffset Start)? fixedMatch = null)
    {
        resources ??= ResourceIds(4);
        var targets = Enumerable.Range(0, targetCount).Select(_ => MatchId.New()).ToArray();
        var matches = targets.Select(id => Match(id, durationMinutes: 90)).ToList();
        var existing = Schedule.Empty;
        if (fixedMatch is not { } placed)
        {
            return new SchedulingRequest(
                HorizonMinutes(WeekMinutes),
                Granularity(5),
                "UTC",
                matches,
                [.. resources.Select(id => Resource(id, H0, availabilityMinutes))],
                existing,
                targets,
                searchBudget: budget);
        }

        matches.Add(Match(placed.Id, durationMinutes: 90));
        existing = ScheduleOf(Assignment(placed.Id, placed.Resource, placed.Start));

        return new SchedulingRequest(
            HorizonMinutes(WeekMinutes),
            Granularity(5),
            "UTC",
            matches,
            [.. resources.Select(id => Resource(id, H0, availabilityMinutes))],
            existing,
            targets,
            searchBudget: budget);
    }

    /// <summary>
    /// Targets that must not overlap each other (MinimumSeparation 0), on a single resource whose horizon holds
    /// <paramref name="slots"/> 60-minute slots. Constrained targets are never grouped, so nothing prunes them.
    /// </summary>
    private static SchedulingRequest PairwiseSeparatedRequest(int targetCount, int slots, SearchBudget? budget)
    {
        var targets = Enumerable.Range(0, targetCount).Select(_ => MatchId.New()).ToArray();
        var separations = new List<MinimumSeparation>();
        for (var i = 0; i < targets.Length; i++)
        {
            for (var j = i + 1; j < targets.Length; j++)
            {
                separations.Add(new MinimumSeparation(targets[i], targets[j], 0));
            }
        }

        var resource = ResourceId.New();
        return new SchedulingRequest(
            HorizonMinutes(slots * 60),
            Granularity(60),
            "UTC",
            [.. targets.Select(id => Match(id))],
            [Resource(resource, H0, slots * 60), Resource(ResourceId.New(), H0, slots * 60)],
            Schedule.Empty,
            targets,
            minimumSeparations: separations,
            searchBudget: budget);
    }

    private static SchedulingRequest RandomRequest(SeededSequence random, SearchBudget? budget = null, bool withParticipants = false)
    {
        var entries = Enumerable.Range(0, 4).Select(_ => EntryId.New()).ToArray();
        var horizonMinutes = random.Next(4, 9) * 30;
        var resources = ResourceIds(random.Next(1, 4));
        var targets = Enumerable.Range(0, random.Next(1, 8)).Select(_ => MatchId.New()).ToArray();
        var durations = new[] { 30, 60 };
        var sharedDuration = durations[random.Next(durations.Length)];
        var offsets = new[] { TimeSpan.Zero, TimeSpan.FromHours(2) };
        var matches = targets
            .Select(id => Match(
                id,
                durationMinutes: random.Next(3) == 0 ? durations[random.Next(durations.Length)] : sharedDuration,
                allowedStartWindows: random.Next(6) == 0 ? [Window(H0.AddMinutes(random.Next(2) * 30), horizonMinutes / 2)] : null,
                allowedResourceIds: random.Next(6) == 0 ? [resources[random.Next(resources.Length)]] : null,
                imposedStart: randomImposedStart(),
                home: withParticipants ? randomParticipant() : null,
                away: withParticipants ? randomParticipant() : null))
            .ToList();

        // Fixed matches: at most one per resource, so they never conflict with each other.
        var assignments = new List<ScheduleAssignment>();
        var fixedIds = new List<MatchId>();
        foreach (var resource in resources.Where(_ => random.Next(3) == 0))
        {
            var fixedId = MatchId.New();
            fixedIds.Add(fixedId);
            matches.Add(Match(fixedId, durationMinutes: 30, home: withParticipants ? randomParticipant() : null));
            assignments.Add(Assignment(fixedId, resource, H0.AddMinutes(random.Next(horizonMinutes / 30) * 15)));
        }

        // A target already placed in Existing is reassignable, not Fixed.
        if (random.Next(4) == 0)
        {
            assignments.Add(Assignment(targets[0], resources[0], H0));
        }

        var precedences = new List<Precedence>();
        var separations = new List<MinimumSeparation>();
        var sameStarts = new List<SameStart>();
        for (var i = 0; i < targets.Length; i++)
        {
            for (var j = i + 1; j < targets.Length; j++)
            {
                AddRandomConstraint(random, targets[i], targets[j], precedences, separations, sameStarts);
            }

            foreach (var fixedId in fixedIds.Where(_ => random.Next(3) == 0))
            {
                AddRandomConstraint(random, fixedId, targets[i], precedences, separations, sameStarts);
            }
        }

        return new SchedulingRequest(
            HorizonMinutes(horizonMinutes),
            Granularity(),
            "UTC",
            matches,
            [.. resources.Select(id => Resource(id, H0, horizonMinutes))],
            new Schedule(assignments),
            targets,
            random.Next(4) == 0 ? new MinimumGapBetweenMatches(30) : null,
            precedences,
            sameStarts,
            separations,
            budget);

        DateTimeOffset? randomImposedStart() =>
            random.Next(8) == 0
                ? H0.AddMinutes(random.Next(horizonMinutes / 30) * 30).ToOffset(offsets[random.Next(offsets.Length)])
                : null;

        ScheduledParticipantRef randomParticipant() =>
            random.Next(4) == 0
                ? ScheduledParticipantRef.UnknownStructural()
                : ScheduledParticipantRef.Known(entries[random.Next(entries.Length)]);
    }

    private static void AddRandomConstraint(
        SeededSequence random,
        MatchId first,
        MatchId second,
        List<Precedence> precedences,
        List<MinimumSeparation> separations,
        List<SameStart> sameStarts)
    {
        switch (random.Next(12))
        {
            case 0:
                precedences.Add(new Precedence(first, second, random.Next(2) * 30));
                break;
            case 1:
                separations.Add(new MinimumSeparation(first, second, random.Next(2) * 30));
                break;
            case 2:
                sameStarts.Add(new SameStart(first, second));
                break;
        }
    }

    /// <summary>
    /// Deterministic linear congruential sequence so every seed always builds the same request.
    /// </summary>
    private sealed class SeededSequence(int seed)
    {
        private ulong _state = (ulong)seed + 1;

        public int Next(int maxExclusive) => Next(0, maxExclusive);

        public int Next(int minInclusive, int maxExclusive)
        {
            _state = unchecked((_state * 6364136223846793005UL) + 1442695040888963407UL);
            return minInclusive + (int)((_state >> 33) % (ulong)(maxExclusive - minInclusive));
        }
    }
}
