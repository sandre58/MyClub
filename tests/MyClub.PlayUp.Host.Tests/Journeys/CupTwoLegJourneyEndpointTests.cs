// -----------------------------------------------------------------------
// <copyright file="CupTwoLegJourneyEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Cup four teams, two legs on entry round: HTTP chain through progression to the next stage.
/// </summary>
[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class CupTwoLegJourneyEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Two_leg_P1_fixture_apply_progression_fills_next_round_and_rejects_et_on_first_legAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var seed = await CupTwoLegHttpSeed.CreateSemiAndFinalAsync(client);
        await CupTwoLegHttpSeed.SetDefaultTwoLegsAsync(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.WireSemiWinnerToFinalSlotAsync(client, seed);
        await CupTwoLegHttpSeed.RunSlotDrawAndMaterializeP1Async(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.StartExploitationAsync(client, seed.CompetitionId, seed.SemiStageId);

        var legs = await CupTwoLegHttpSeed.ReadTwoLegAttachmentsAsync(client, seed.SemiStageId);
        legs.Leg1Index.Should().Be(1);
        legs.Leg2Index.Should().Be(2);

        var teamAEntryId = legs.Leg1HomeEntryId;
        var teamBEntryId = legs.Leg1AwayEntryId;
        teamAEntryId.Should().NotBe(teamBEntryId);
        legs.Leg2HomeEntryId.Should().Be(teamBEntryId);
        legs.Leg2AwayEntryId.Should().Be(teamAEntryId);

        using (var startLeg1 = await client.PostAsync($"/api/matches/{legs.Leg1MatchId}/start", null))
        {
            startLeg1.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var etLeg1 = await client.PostAsJsonAsync(
                   $"/api/matches/{legs.Leg1MatchId}/finish",
                   new FinishMatchRequest(ResultType.Played, 1, 1, ExtraTimePlayed: true, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
                   HostJson.Options))
        {
            etLeg1.StatusCode.Should().Be(HttpStatusCode.Conflict);
            var problem = await etLeg1.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
            GetCode(problem).Should().Be(ApplicationErrorCodes.ExtraTimeOrShootoutOnNonFinalLeg);
        }

        // Aller (manche 1) : A domicile 2-0 B extérieur.
        using (var finishLeg1 = await client.PostAsJsonAsync(
                   $"/api/matches/{legs.Leg1MatchId}/finish",
                   new FinishMatchRequest(ResultType.Played, 2, 0, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
                   HostJson.Options))
        {
            finishLeg1.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var leg1DetailAfterFirstLeg = await client.GetAsync($"/api/matches/{legs.Leg1MatchId}"))
        {
            leg1DetailAfterFirstLeg.StatusCode.Should().Be(HttpStatusCode.OK);
            var leg1Detail = await leg1DetailAfterFirstLeg.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            leg1Detail!.Confrontation.Should().NotBeNull();
            leg1Detail.Confrontation!.ViewingLegIndex.Should().Be(1);
            leg1Detail.Confrontation.Aggregate.Should().NotBeNull();
            leg1Detail.Confrontation.Aggregate!.CompletedLegCount.Should().Be(1);
            leg1Detail.Confrontation.Aggregate.FirstEntryGoals.Should().Be(2);
            leg1Detail.Confrontation.Aggregate.SecondEntryGoals.Should().Be(0);
            leg1Detail.Confrontation.Aggregate.Tie.Should().BeNull();
        }

        using (var leg2DetailBeforeReturn = await client.GetAsync($"/api/matches/{legs.Leg2MatchId}"))
        {
            leg2DetailBeforeReturn.StatusCode.Should().Be(HttpStatusCode.OK);
            var leg2Open = await leg2DetailBeforeReturn.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            leg2Open!.Confrontation.Should().NotBeNull();
            leg2Open.Confrontation!.ViewingLegIndex.Should().Be(2);
            leg2Open.Confrontation.Aggregate!.CompletedLegCount.Should().Be(1);
            leg2Open.Confrontation.Aggregate.FirstEntryGoals.Should().Be(2);
            leg2Open.Confrontation.Aggregate.SecondEntryGoals.Should().Be(0);
        }

        using (var startLeg2 = await client.PostAsync($"/api/matches/{legs.Leg2MatchId}/start", null))
        {
            startLeg2.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        // Retour (manche 2, côtés inversés) : B domicile 1-0 A — A perd la manche, agrégat 2-1 pour A.
        using (var finishLeg2 = await client.PostAsJsonAsync(
                   $"/api/matches/{legs.Leg2MatchId}/finish",
                   new FinishMatchRequest(ResultType.Played, 1, 0, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
                   HostJson.Options))
        {
            finishLeg2.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var leg2DetailAfterReturn = await client.GetAsync($"/api/matches/{legs.Leg2MatchId}"))
        {
            leg2DetailAfterReturn.StatusCode.Should().Be(HttpStatusCode.OK);
            var leg2Finished = await leg2DetailAfterReturn.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            var agg = leg2Finished!.Confrontation!.Aggregate;
            agg.Should().NotBeNull();
            agg.CompletedLegCount.Should().Be(2);
            agg.FirstEntryGoals.Should().Be(2);
            agg.SecondEntryGoals.Should().Be(1);
            agg.Tie.Should().BeNull();
        }

        using var progression = await client.PostAsync(
            $"/api/stages/{seed.SemiStageId}/fixtures/{legs.FixtureId}/apply-progression",
            null);
        progression.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var finalOverview = await client.GetAsync($"/api/stages/{seed.FinalStageId}");
        finalOverview.StatusCode.Should().Be(HttpStatusCode.OK);
        var final = await finalOverview.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        var qualifiedSlot = final!.Slots.Single(s => s.SlotKey == "S1");
        qualifiedSlot.EntryId.Should().NotBeNull();
        qualifiedSlot.EntryId.Should().Be(teamAEntryId);
    }

    [IntegrationFact]
    public async Task Two_leg_aggregate_tie_ET_on_return_leg_applies_progressionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var seed = await CupTwoLegHttpSeed.CreateSemiAndFinalAsync(client);
        using (var tie = await client.PutAsJsonAsync(
                   $"/api/stages/{seed.SemiStageId}/tie-format",
                   new ReplaceStageDefaultTieFormatRequest(
                       Clear: false,
                       NumberOfLegs: 2,
                       HasAwayGoalsRule: false,
                       HasExtraTimeRule: true,
                       HasPenaltyShootoutRule: true),
                   HostJson.Options))
        {
            tie.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        await CupTwoLegHttpSeed.WireSemiWinnerToFinalSlotAsync(client, seed);
        await CupTwoLegHttpSeed.RunSlotDrawAndMaterializeP1Async(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.StartExploitationAsync(client, seed.CompetitionId, seed.SemiStageId);

        var (fixtureId, leg1MatchId, leg2MatchId, _, _, teamAEntryId, teamBEntryId, _, _) = await CupTwoLegHttpSeed.ReadTwoLegAttachmentsAsync(client, seed.SemiStageId);

        // Aller A 1-0 B, retour B 1-0 A (agrégat 1-1) ; prolongation sans but, TAB décisif pour B (buts à l'extérieur off).
        await StartAndFinishAsync(client, leg1MatchId, homeGoals: 1, awayGoals: 0);
        await client.PostAsync($"/api/matches/{leg2MatchId}/start", null);
        using (var finishLeg2 = await client.PostAsJsonAsync(
                   $"/api/matches/{leg2MatchId}/finish",
                   new FinishMatchRequest(
                       ResultType.Played,
                       HomeGoals: 1,
                       AwayGoals: 0,
                       ExtraTimePlayed: true,
                       PenaltyShootoutHomeGoals: 5,
                       PenaltyShootoutAwayGoals: 4,
                       ExpectedRunningScore: new RunningScoreRequest(0, 0)),
                   HostJson.Options))
        {
            finishLeg2.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var leg1Detail = await client.GetAsync($"/api/matches/{leg1MatchId}"))
        {
            leg1Detail.StatusCode.Should().Be(HttpStatusCode.OK);
            var leg1 = await leg1Detail.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            leg1!.Result!.HomeGoals.Should().Be(1);
            leg1.Result.AwayGoals.Should().Be(0);
            leg1.Result.Shootout.Should().BeNull();
        }

        using (var leg2Detail = await client.GetAsync($"/api/matches/{leg2MatchId}"))
        {
            leg2Detail.StatusCode.Should().Be(HttpStatusCode.OK);
            var leg2 = await leg2Detail.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            leg2!.Result!.HomeGoals.Should().Be(1);
            leg2.Result.AwayGoals.Should().Be(0);
            leg2.Result.ExtraTimePlayed.Should().BeTrue();
            leg2.Result.Shootout.Should().Be(new MatchScoreDto(5, 4));
        }

        using var progression = await client.PostAsync(
            $"/api/stages/{seed.SemiStageId}/fixtures/{fixtureId}/apply-progression",
            null);
        progression.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var finalOverview = await client.GetAsync($"/api/stages/{seed.FinalStageId}");
        var final = await finalOverview.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        final!.Slots.Single(s => s.SlotKey == "S1").EntryId.Should().Be(teamBEntryId);
        final.Slots.Single(s => s.SlotKey == "S1").EntryId.Should().NotBe(teamAEntryId);
    }

    [IntegrationFact]
    public async Task Two_leg_aggregate_tie_draw_at_0_0_ET_TAB_on_return_promotes_shootout_winnerAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var seed = await CupTwoLegHttpSeed.CreateSemiAndFinalAsync(client);
        await CupTwoLegHttpSeed.SetDefaultTwoLegsAsync(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.WireSemiWinnerToFinalSlotAsync(client, seed);
        await CupTwoLegHttpSeed.RunSlotDrawAndMaterializeP1Async(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.StartExploitationAsync(client, seed.CompetitionId, seed.SemiStageId);

        var (fixtureId, leg1MatchId, leg2MatchId, _, _, teamAEntryId, teamBEntryId, _, _) = await CupTwoLegHttpSeed.ReadTwoLegAttachmentsAsync(client, seed.SemiStageId);

        // Aller A 1-0 B, retour 0-0 au temps réglementaire → agrégat 1-1 ; TAB au retour désigne A.
        await StartAndFinishAsync(client, leg1MatchId, homeGoals: 1, awayGoals: 0);
        await client.PostAsync($"/api/matches/{leg2MatchId}/start", null);
        using (var finishLeg2 = await client.PostAsJsonAsync(
                   $"/api/matches/{leg2MatchId}/finish",
                   new FinishMatchRequest(
                       ResultType.Played,
                       HomeGoals: 0,
                       AwayGoals: 0,
                       ExtraTimePlayed: true,
                       PenaltyShootoutHomeGoals: 4,
                       PenaltyShootoutAwayGoals: 5,
                       ExpectedRunningScore: new RunningScoreRequest(0, 0)),
                   HostJson.Options))
        {
            finishLeg2.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var progression = await client.PostAsync(
            $"/api/stages/{seed.SemiStageId}/fixtures/{fixtureId}/apply-progression",
            null);
        progression.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var finalOverview = await client.GetAsync($"/api/stages/{seed.FinalStageId}");
        var final = await finalOverview.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        final!.Slots.Single(s => s.SlotKey == "S1").EntryId.Should().Be(teamAEntryId);
        final.Slots.Single(s => s.SlotKey == "S1").EntryId.Should().NotBe(teamBEntryId);
    }

    [IntegrationFact]
    public async Task Aggregate_tie_TAB_overview_consultation_read_path_exposes_leg_scores_only_and_progression_promotes_BAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var seed = await CupTwoLegHttpSeed.CreateSemiAndFinalAsync(client);
        using (var tie = await client.PutAsJsonAsync(
                   $"/api/stages/{seed.SemiStageId}/tie-format",
                   new ReplaceStageDefaultTieFormatRequest(
                       Clear: false,
                       NumberOfLegs: 2,
                       HasAwayGoalsRule: false,
                       HasExtraTimeRule: true,
                       HasPenaltyShootoutRule: true),
                   HostJson.Options))
        {
            tie.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        await CupTwoLegHttpSeed.WireSemiWinnerToFinalSlotAsync(client, seed);
        await CupTwoLegHttpSeed.RunSlotDrawAndMaterializeP1Async(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.StartExploitationAsync(client, seed.CompetitionId, seed.SemiStageId);

        var (fixtureId, leg1MatchId, leg2MatchId, _, _, _, teamBEntryId, _, _) = await CupTwoLegHttpSeed.ReadTwoLegAttachmentsAsync(client, seed.SemiStageId);

        await StartAndFinishAsync(client, leg1MatchId, homeGoals: 1, awayGoals: 0);
        await client.PostAsync($"/api/matches/{leg2MatchId}/start", null);
        using (var finishLeg2 = await client.PostAsJsonAsync(
                   $"/api/matches/{leg2MatchId}/finish",
                   new FinishMatchRequest(
                       ResultType.Played,
                       HomeGoals: 1,
                       AwayGoals: 0,
                       ExtraTimePlayed: true,
                       PenaltyShootoutHomeGoals: 5,
                       PenaltyShootoutAwayGoals: 4,
                       ExpectedRunningScore: new RunningScoreRequest(0, 0)),
                   HostJson.Options))
        {
            finishLeg2.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using (var overviewResponse = await client.GetAsync($"/api/competitions/{seed.CompetitionId}/overview"))
        {
            overviewResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var overview = await overviewResponse.Content.ReadFromJsonAsync<OverviewViewDto>(HostJson.Options);
            overview!.CompetitionOutcome.Should().BeNull();

            var matchLines = new[] { overview.OperationalFocus.RecentUnit, overview.OperationalFocus.NextUnit }
                .Where(unit => unit is not null)
                .SelectMany(unit => unit!.Matches)
                .Where(line => line.MatchId == leg1MatchId || line.MatchId == leg2MatchId)
                .ToArray();
            matchLines.Should().HaveCount(2);
            matchLines.Select(line => line.Score).Should().AllSatisfy(score =>
            {
                score.Should().NotBeNull();
                score.HomeGoals.Should().Be(1);
                score.AwayGoals.Should().Be(0);
            });
        }

        using (var consultationResponse = await client.GetAsync($"/api/competitions/{seed.CompetitionId}/consultation"))
        {
            consultationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var consultation = await consultationResponse.Content.ReadFromJsonAsync<ConsultationViewDto>(HostJson.Options);
            consultation!.Standings.Applicable.Should().BeFalse();
            consultation.Standings.NotApplicableReason.Should().Be(ConsultationAssembler.NotApplicableCupFormat);

            var legResults = consultation.Results
                .Where(row => row.MatchId == leg1MatchId || row.MatchId == leg2MatchId)
                .ToArray();
            legResults.Should().HaveCount(2);
            legResults.Select(row => row.Score).Should().AllSatisfy(score =>
            {
                score.Should().NotBeNull();
                score.HomeGoals.Should().Be(1);
                score.AwayGoals.Should().Be(0);
            });
        }

        using (var scope = factory.Services.CreateScope())
        {
            var executor = scope.ServiceProvider.GetRequiredService<UseCaseExecutor>();
            var overview = await executor.GetOverviewViewAsync(new CompetitionId(seed.CompetitionId));
            overview.CompetitionOutcome.Should().BeNull();

            var repository = scope.ServiceProvider.GetRequiredService<Application.Abstractions.IMatchRepository>();
            var leg1 = await repository.GetByIdReadOnlyAsync(new MatchId(leg1MatchId));
            var leg2 = await repository.GetByIdReadOnlyAsync(new MatchId(leg2MatchId));
            var snapshots = StandingMatchAssembler.Assemble([leg1!, leg2!]);
            snapshots.Should().HaveCount(2);
            snapshots.Should().OnlyContain(s => s.HomeGoals == 1 && s.AwayGoals == 0);
        }

        using var progression = await client.PostAsync(
            $"/api/stages/{seed.SemiStageId}/fixtures/{fixtureId}/apply-progression",
            null);
        progression.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var finalOverview = await client.GetAsync($"/api/stages/{seed.FinalStageId}");
        var final = await finalOverview.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options);
        final!.Slots.Single(s => s.SlotKey == "S1").EntryId.Should().Be(teamBEntryId);
    }

    [IntegrationFact]
    public async Task Cup_two_leg_materialized_dematerialize_before_any_play_succeedsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var seed = await CupTwoLegHttpSeed.CreateSemiAndFinalAsync(client);
        await CupTwoLegHttpSeed.SetDefaultTwoLegsAsync(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.WireSemiWinnerToFinalSlotAsync(client, seed);
        await CupTwoLegHttpSeed.RunSlotDrawAndMaterializeP1Async(client, seed.SemiStageId);

        using var dematerialize = await client.PostAsync(
            $"/api/stages/{seed.SemiStageId}/matches/dematerialize",
            null);
        dematerialize.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await dematerialize.Content.ReadFromJsonAsync<DematerializePhaseResponse>(HostJson.Options);
        body!.RemovedMatchCount.Should().BeGreaterThan(0);

        using var structure = await client.GetAsync($"/api/competitions/{seed.CompetitionId}/structure");
        var view = await structure.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view!.Readiness.AttachedMatchCount.Should().Be(0);
    }

    [IntegrationFact]
    public async Task Cup_two_leg_dematerialize_blocked_after_first_leg_scoredAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var seed = await CupTwoLegHttpSeed.CreateSemiAndFinalAsync(client);
        await CupTwoLegHttpSeed.SetDefaultTwoLegsAsync(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.WireSemiWinnerToFinalSlotAsync(client, seed);
        await CupTwoLegHttpSeed.RunSlotDrawAndMaterializeP1Async(client, seed.SemiStageId);
        await CupTwoLegHttpSeed.StartExploitationAsync(client, seed.CompetitionId, seed.SemiStageId);

        var legs = await CupTwoLegHttpSeed.ReadTwoLegAttachmentsAsync(client, seed.SemiStageId);
        await StartAndFinishAsync(client, legs.Leg1MatchId, homeGoals: 1, awayGoals: 0);

        using var dematerialize = await client.PostAsync(
            $"/api/stages/{seed.SemiStageId}/matches/dematerialize",
            null);
        dematerialize.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problem = await dematerialize.Content.ReadFromJsonAsync<ProblemDetails>(HostJson.Options);
        GetCode(problem).Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [IntegrationFact]
    public async Task Put_stage_tie_format_persists_defaultAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var seed = await CupTwoLegHttpSeed.CreateSemiAndFinalAsync(client);

        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{seed.SemiStageId}/tie-format",
            new ReplaceStageDefaultTieFormatRequest(Clear: false, NumberOfLegs: 2),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var structure = await GetStructureAsync(client, seed.CompetitionId);
        var semi = structure.Stages.Single(s => s.StageId == seed.SemiStageId);
        semi.DefaultTieFormat.Should().NotBeNull();
        semi.DefaultTieFormat!.NumberOfLegs.Should().Be(2);
        semi.DefaultTieFormat.AggregateScoring.Should().BeTrue();
    }

    [IntegrationFact]
    public async Task Put_round_tie_format_persists_round_overrideAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();

        var seed = await CupTwoLegHttpSeed.CreateSemiAndFinalAsync(client);
        await CupTwoLegHttpSeed.SetDefaultTwoLegsAsync(client, seed.SemiStageId);

        using var overview = await client.GetAsync($"/api/stages/{seed.SemiStageId}");
        var roundId = (await overview.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options))!
            .Rounds[0]
            .Id;

        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{seed.SemiStageId}/rounds/{roundId}/tie-format",
            new ReplaceRoundTieFormatRequest(Clear: false, NumberOfLegs: 1),
            HostJson.Options);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var structure = await GetStructureAsync(client, seed.CompetitionId);
        var semi = structure.Stages.Single(s => s.StageId == seed.SemiStageId);
        var roundRef = semi.ConfrontationSegments!
            .SelectMany(segment => segment.Rounds)
            .Single(round => round.RoundId == roundId);
        roundRef.InheritsDefaultTieFormat.Should().BeFalse();
        semi.ConfrontationSegments!
            .Single(segment => segment.Rounds.Any(r => r.RoundId == roundId))
            .NumberOfLegs.Should().Be(1);
    }

    private static async Task StartAndFinishAsync(
        HttpClient client,
        Guid matchId,
        int homeGoals,
        int awayGoals)
    {
        using (var start = await client.PostAsync($"/api/matches/{matchId}/start", null))
        {
            start.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var finish = await client.PostAsJsonAsync(
            $"/api/matches/{matchId}/finish",
            new FinishMatchRequest(ResultType.Played, homeGoals, awayGoals, ExpectedRunningScore: new RunningScoreRequest(0, 0)),
            HostJson.Options);
        finish.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static async Task<StructureViewDto> GetStructureAsync(HttpClient client, Guid competitionId)
    {
        using var response = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options))!;
    }

    private static string? GetCode(ProblemDetails? problem) =>
        problem is null || !problem.Extensions.TryGetValue("code", out var raw) || raw is null
            ? null
            : raw switch
            {
                string text => text,
                JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
                _ => raw.ToString()
            };

    private sealed record CupSemiFinalSeed(
        Guid CompetitionId,
        Guid SemiStageId,
        Guid FinalStageId,
        Guid SemiRoundId);

    private static class CupTwoLegHttpSeed
    {
        public static async Task<CupSemiFinalSeed> CreateSemiAndFinalAsync(HttpClient client)
        {
            using var create = await client.PostAsJsonAsync(
                "/api/competitions",
                new CreateCompetitionRequest($"Cup-AR {Guid.CreateVersion7():N}"),
                HostJson.Options);
            create.EnsureSuccessStatusCode();
            var competitionId =
                (await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;

            for (var i = 0; i < 4; i++)
            {
                using var entry = await client.PostAsJsonAsync(
                    $"/api/competitions/{competitionId}/entries",
                    new AddEntryRequest($"Équipe {i + 1}"),
                    HostJson.Options);
                entry.EnsureSuccessStatusCode();
            }

            using var structure = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/structure",
                new ConfigureStructureRequest(StructureFormatKind.Cup, BracketSize: 4),
                HostJson.Options);
            structure.EnsureSuccessStatusCode();
            var semiStageId = (await structure.Content.ReadFromJsonAsync<ConfigureStructureResponse>(HostJson.Options))!
                .Structure.Format.PrimaryStageId!.Value;

            using var finalStage = await client.PostAsJsonAsync(
                $"/api/competitions/{competitionId}/stages",
                new AddCompetitionStageRequest(StructureFormatKind.Cup, "Finale", BracketSize: 2),
                HostJson.Options);
            finalStage.StatusCode.Should().Be(HttpStatusCode.Created);
            var finalStageId = (await finalStage.Content.ReadFromJsonAsync<AddCompetitionStageResponse>(HostJson.Options))!
                .StageId;

            using var overview = await client.GetAsync($"/api/stages/{semiStageId}");
            var roundId = (await overview.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options))!
                .Rounds[0]
                .Id;

            return new CupSemiFinalSeed(competitionId, semiStageId, finalStageId, roundId);
        }

        public static async Task SetDefaultTwoLegsAsync(HttpClient client, Guid semiStageId)
        {
            using var response = await client.PutAsJsonAsync(
                $"/api/stages/{semiStageId}/tie-format",
                new ReplaceStageDefaultTieFormatRequest(
                    Clear: false,
                    NumberOfLegs: 2,
                    HasExtraTimeRule: true,
                    HasPenaltyShootoutRule: true),
                HostJson.Options);
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        public static async Task WireSemiWinnerToFinalSlotAsync(HttpClient client, CupSemiFinalSeed seed)
        {
            using var progression = await client.PutAsJsonAsync(
                $"/api/stages/{seed.SemiStageId}/progression-rules",
                new ReplaceStageProgressionRulesRequest(
                (await HostStageRulesHttpHelpers.ReadStageAsync(client, seed.CompetitionId, seed.SemiStageId)).ProgressionRulesVersion,
                [
                    new ProgressionIntentRequest(
                        IntentId: null,
                        Order: 1,
                        RoundId: seed.SemiRoundId,
                        Outcome: ProgressionOutcome.Winner,
                        DestinationStageId: seed.FinalStageId,
                        DestinationSlotKeys: ["S1", "S2"])
                ]),
                HostJson.Options);
            if (progression.StatusCode != HttpStatusCode.NoContent)
            {
                var body = await progression.Content.ReadAsStringAsync();
                throw new InvalidOperationException(
                    $"PUT progression-rules failed {(int)progression.StatusCode}: {body}");
            }

            using var affectation = await client.PutAsJsonAsync(
                $"/api/stages/{seed.SemiStageId}/manual-entries",
                new ReplaceStageManualEntriesRequest(await ReadActiveEntryIdsAsync(client, seed.CompetitionId), []),
                HostJson.Options);
            affectation.EnsureSuccessStatusCode();
        }

        public static async Task RunSlotDrawAndMaterializeP1Async(HttpClient client, Guid semiStageId)
        {
            using (var drawRules = await client.PutAsJsonAsync(
                       $"/api/stages/{semiStageId}/draw-rules",
                       new ReplaceStageDrawRulesRequest(Clear: false, Mode: DrawMode.Random),
                       HostJson.Options))
            {
                drawRules.EnsureSuccessStatusCode();
            }

            using var createDraw = await client.PostAsJsonAsync(
                $"/api/stages/{semiStageId}/draws",
                new CreateDrawRequest(DrawResolutionKind.Slot),
                HostJson.Options);
            createDraw.EnsureSuccessStatusCode();
            var draw = await createDraw.Content.ReadFromJsonAsync<DrawSummaryDto>(HostJson.Options);

            using (var inputs = await client.PostAsync($"/api/stages/{semiStageId}/draws/{draw!.DrawId}/inputs", null))
            {
                inputs.EnsureSuccessStatusCode();
            }

            using (var generate = await client.PostAsync(
                       $"/api/stages/{semiStageId}/draws/{draw.DrawId}/generate",
                       null))
            {
                generate.EnsureSuccessStatusCode();
            }

            using (var publish = await client.PostAsync(
                       $"/api/stages/{semiStageId}/draws/{draw.DrawId}/publish",
                       null))
            {
                publish.EnsureSuccessStatusCode();
            }

            using (var apply = await client.PostAsync($"/api/stages/{semiStageId}/draws/{draw.DrawId}/apply", null))
            {
                apply.StatusCode.Should().Be(HttpStatusCode.NoContent);
            }

            using (var prepare = await HostStageHttpHelpers.PostPrepareAsync(client, semiStageId))
            {
                if (prepare.StatusCode != HttpStatusCode.NoContent)
                {
                    throw new InvalidOperationException(
                        $"POST prepare failed {(int)prepare.StatusCode}: {await prepare.Content.ReadAsStringAsync()}");
                }
            }

            using var materialize = await client.PostAsJsonAsync(
                $"/api/stages/{semiStageId}/matches/materialize-from-slots",
                new MaterializeCupFromOccupiedSlotsRequest(["P1", "P2"]),
                HostJson.Options);
            materialize.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await materialize.Content.ReadFromJsonAsync<MaterializeMatchesResponse>(HostJson.Options);
            body!.CreatedCount.Should().Be(4);
        }

        public static async Task StartExploitationAsync(HttpClient client, Guid competitionId, Guid semiStageId)
        {
            using (var compPrepare = await client.PostAsync(
                       $"/api/competitions/{competitionId}/prepare",
                       null))
            {
                compPrepare.StatusCode.Should().Be(HttpStatusCode.NoContent);
            }

            using (var stageStart = await HostStageHttpHelpers.PostStartAsync(client, semiStageId))
            {
                if (stageStart.StatusCode != HttpStatusCode.NoContent)
                {
                    throw new InvalidOperationException(
                        $"POST stage start failed {(int)stageStart.StatusCode}: {await stageStart.Content.ReadAsStringAsync()}");
                }
            }

            using var competitionStart = await client.PostAsync(
                $"/api/competitions/{competitionId}/start",
                null);
            competitionStart.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        public static async Task<TwoLegFixtureAttachments> ReadTwoLegAttachmentsAsync(
            HttpClient client,
            Guid semiStageId)
        {
            using var overview = await client.GetAsync($"/api/stages/{semiStageId}");
            var stage = (await overview.Content.ReadFromJsonAsync<StageOverviewDto>(HostJson.Options))!;
            var p1 = stage.BracketPairs.OrderBy(p => p.PairKey, StringComparer.Ordinal).First();
            var fixture = stage.Rounds
                .SelectMany(round => round.Fixtures)
                .Single(f =>
                    f.SlotAKey == p1.SlotAKey
                    && f.SlotBKey == p1.SlotBKey
                    && f.Attachments.Count == 2);

            var leg1 = fixture.Attachments.Single(a => a.LegIndex == 1);
            var leg2 = fixture.Attachments.Single(a => a.LegIndex == 2);

            using var leg1Detail = await client.GetAsync($"/api/matches/{leg1.MatchId}");
            var leg1Body = await leg1Detail.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);
            using var leg2Detail = await client.GetAsync($"/api/matches/{leg2.MatchId}");
            var leg2Body = await leg2Detail.Content.ReadFromJsonAsync<MatchDetailDto>(HostJson.Options);

            return new TwoLegFixtureAttachments(
                fixture.Id,
                leg1.MatchId,
                leg2.MatchId,
                leg1.LegIndex,
                leg2.LegIndex,
                leg1Body!.Home.EntryId!.Value,
                leg1Body.Away.EntryId!.Value,
                leg2Body!.Home.EntryId!.Value,
                leg2Body.Away.EntryId!.Value);
        }

        private static async Task<Guid[]> ReadActiveEntryIdsAsync(HttpClient client, Guid competitionId)
        {
            using var structure = await client.GetAsync($"/api/competitions/{competitionId}/structure");
            var view = await structure.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
            return [.. view!.Participants.Entries.Select(entry => entry.EntryId)];
        }
    }

    private sealed record TwoLegFixtureAttachments(
        Guid FixtureId,
        Guid Leg1MatchId,
        Guid Leg2MatchId,
        int Leg1Index,
        int Leg2Index,
        Guid Leg1HomeEntryId,
        Guid Leg1AwayEntryId,
        Guid Leg2HomeEntryId,
        Guid Leg2AwayEntryId);
}
