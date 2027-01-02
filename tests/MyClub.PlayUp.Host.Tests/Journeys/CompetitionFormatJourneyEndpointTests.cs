// -----------------------------------------------------------------------
// <copyright file="CompetitionFormatJourneyEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;
using Score = MyClub.PlayUp.Host.Tests.CompetitionJourneyClient.PlannedScore;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// One HTTP journey per competition format, from creation to completion, through public routes only.
/// Expected standings are computed by hand with 3 points for a win and 1 for a draw.
/// </summary>
[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed class CompetitionFormatJourneyEndpointTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Championship_with_forfeit_and_walkover_completes_with_expected_standingsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var journey = await CompetitionJourneyClient.CreateAsync(client, "League", "Ants", "Bees", "Cats", "Dogs");
        var stageId = await journey.ConfigureStructureAsync(
            new ConfigureStructureRequest(StructureFormatKind.Championship));
        await journey.SetEveryTeamAsManualEntryAsync(stageId);

        await MaterializeAndStartAsync(journey, stageId);

        var matches = await journey.MatchesAsync(stageId);
        matches.Should().HaveCount(6);
        await journey.PlayAsync(
            matches,
            new Score("Ants", 2, 0, "Bees"),
            new Score("Ants", 1, 1, "Cats"),
            new Score("Ants", 3, 0, "Dogs", ResultType.Forfeit),
            new Score("Bees", 2, 1, "Cats"),
            new Score("Bees", 1, 0, "Dogs"),
            new Score("Cats", 3, 0, "Dogs", ResultType.WalkOver));

        await journey.CompleteStageAsync(stageId);
        await journey.CompleteCompetitionAsync();

        var consultation = await journey.ConsultationAsync();
        consultation.Status.Should().Be(CompetitionStatus.Completed);
        var table = consultation.Standings.Tables.Should().ContainSingle().Subject;
        AssertStandings(
            table,
            new Row("Ants", 3, 2, 1, 0, 6, 1, 7),
            new Row("Bees", 3, 2, 0, 1, 3, 3, 6),
            new Row("Cats", 3, 1, 1, 1, 5, 3, 4),
            new Row("Dogs", 3, 0, 0, 3, 0, 7, 0));

        await AssertOutcomeAsync(journey, "Ants", "Bees", "Cats", "Dogs");
    }

    [IntegrationFact]
    public async Task Swiss_two_rounds_completes_with_expected_standingsAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var journey = await CompetitionJourneyClient.CreateAsync(client, "Swiss", "Ants", "Bees", "Cats", "Dogs");
        var stageId = await journey.ConfigureStructureAsync(
            new ConfigureStructureRequest(StructureFormatKind.Swiss, SwissRoundCount: 2, SwissTeamCount: 4));
        await journey.SetEveryTeamAsManualEntryAsync(stageId);

        string[] seeded = ["Ants", "Bees", "Cats", "Dogs"];
        for (var index = 0; index < seeded.Length; index++)
        {
            await journey.PutAsync(
                $"/api/stages/{stageId}/slots/S{index + 1}/assignment",
                new AssignEntryToSlotRequest(journey.Id(seeded[index]), null));
        }

        await journey.PostAsync($"/api/stages/{stageId}/prepare");
        await journey.PostAsync($"/api/competitions/{journey.CompetitionId}/prepare");
        await journey.PostAsync(
            $"/api/stages/{stageId}/matches/materialize-from-slots",
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));
        await journey.PostAsync($"/api/stages/{stageId}/start");
        await journey.PostAsync($"/api/competitions/{journey.CompetitionId}/start");

        var roundOne = await journey.MatchesAsync(stageId);
        await journey.PlayAsync(
            roundOne,
            new Score("Ants", 2, 0, "Bees"),
            new Score("Cats", 1, 0, "Dogs"));

        await journey.PostAsync(
            $"/api/stages/{stageId}/swiss/generate-next-round",
            new GenerateNextRoundRequest());

        // Round two pairs the two winners together and the two losers together.
        var roundTwo = (await journey.MatchesAsync(stageId))
            .Where(match => match.Status == MatchStatus.Scheduled)
            .ToList();
        await journey.PlayAsync(
            roundTwo,
            new Score("Ants", 1, 0, "Cats"),
            new Score("Bees", 1, 1, "Dogs"));

        await journey.CompleteStageAsync(stageId);
        await journey.CompleteCompetitionAsync();

        var consultation = await journey.ConsultationAsync();
        consultation.Status.Should().Be(CompetitionStatus.Completed);
        var table = consultation.Standings.Tables.Should().ContainSingle().Subject;
        AssertStandings(
            table,
            new Row("Ants", 2, 2, 0, 0, 3, 0, 6),
            new Row("Cats", 2, 1, 0, 1, 1, 1, 3),
            new Row("Dogs", 2, 0, 1, 1, 1, 2, 1),
            new Row("Bees", 2, 0, 1, 1, 1, 3, 1));

        await AssertOutcomeAsync(journey, "Ants", "Cats", "Dogs", "Bees");
    }

    [IntegrationFact]
    public async Task Groups_then_cup_completes_with_expected_standings_and_winnerAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var journey = await CompetitionJourneyClient.CreateAsync(
            client,
            "Groups and cup",
            "Ants",
            "Bees",
            "Cats",
            "Dogs",
            "Eels",
            "Foxes");
        var groupsId = await journey.ConfigureStructureAsync(
            new ConfigureStructureRequest(StructureFormatKind.Groups, GroupCount: 2, ParticipantsPerGroup: 3));
        var cupId = await journey.AddStageAsync(
            new AddCompetitionStageRequest(StructureFormatKind.Cup, "Finals", FirstRoundConfrontations: 2, RoundCount: 2));
        await ConfigureKnockoutAsync(journey, cupId);
        await journey.SetEveryTeamAsManualEntryAsync(groupsId);

        var groups = (await journey.StageAsync(groupsId)).Groups;
        await journey.PutAsync(
            $"/api/stages/{groupsId}/groups/{groups[0].Id}/membership",
            new SetGroupEntriesRequest([journey.Id("Ants"), journey.Id("Bees"), journey.Id("Cats")], []));
        await journey.PutAsync(
            $"/api/stages/{groupsId}/groups/{groups[1].Id}/membership",
            new SetGroupEntriesRequest([journey.Id("Dogs"), journey.Id("Eels"), journey.Id("Foxes")], []));

        // Each group winner meets the runner-up of the other group.
        await journey.PutAsync(
            $"/api/stages/{groupsId}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
            await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, groupsId),
            [
                GroupPlace(1, groups[0].Id, 1, cupId, "S1"),
                GroupPlace(2, groups[1].Id, 2, cupId, "S2"),
                GroupPlace(3, groups[1].Id, 1, cupId, "S3"),
                GroupPlace(4, groups[0].Id, 2, cupId, "S4")
            ]));

        await MaterializeAndStartAsync(journey, groupsId);

        var groupMatches = await journey.MatchesAsync(groupsId);
        groupMatches.Should().HaveCount(6);
        await journey.PlayAsync(
            groupMatches,
            new Score("Ants", 2, 0, "Bees"),
            new Score("Ants", 3, 1, "Cats"),
            new Score("Bees", 1, 0, "Cats"),
            new Score("Dogs", 0, 1, "Eels"),
            new Score("Dogs", 2, 2, "Foxes"),
            new Score("Eels", 2, 0, "Foxes"));
        await journey.CompleteStageAsync(groupsId);

        var tables = (await journey.ConsultationAsync()).Standings.Tables
            .Where(table => table.GroupId is not null)
            .ToDictionary(table => table.GroupId!.Value);
        AssertStandings(
            tables[groups[0].Id],
            new Row("Ants", 2, 2, 0, 0, 5, 1, 6),
            new Row("Bees", 2, 1, 0, 1, 1, 2, 3),
            new Row("Cats", 2, 0, 0, 2, 1, 4, 0));
        AssertStandings(
            tables[groups[1].Id],
            new Row("Eels", 2, 2, 0, 0, 3, 0, 6),
            new Row("Dogs", 2, 0, 1, 1, 2, 3, 1),
            new Row("Foxes", 2, 0, 1, 1, 2, 4, 1));

        // Dogs and Foxes are level on points; Dogs have the better goal difference (-1 against -2).
        await journey.PostAsync($"/api/stages/{groupsId}/qualification/apply", HttpStatusCode.OK);
        var qualified = await journey.StageAsync(cupId);
        string[] entrySlots = ["S1", "S2", "S3", "S4"];
        entrySlots.Select(key => qualified.Slots.Single(slot => slot.SlotKey == key))
            .Select(slot => journey.Name(slot.EntryId!.Value))
            .Should().Equal("Ants", "Dogs", "Eels", "Bees");

        await journey.PostAsync($"/api/stages/{cupId}/prepare");
        await journey.PostAsync(
            $"/api/stages/{cupId}/matches/materialize-from-slots",
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));
        await journey.PostAsync($"/api/stages/{cupId}/start");

        var semiFinals = await journey.MatchesAsync(cupId);
        await journey.PlayAsync(
            semiFinals,
            new Score("Ants", 4, 0, "Dogs"),
            new Score("Eels", 0, 1, "Bees"));
        var finalMatch = await AdvanceToFinalAsync(journey, cupId, semiFinals);
        await journey.PlayAsync([finalMatch], new Score("Bees", 2, 1, "Ants"));

        await journey.CompleteStageAsync(cupId);
        await journey.CompleteCompetitionAsync();

        await AssertOutcomeAsync(journey, "Bees", "Ants");
    }

    [IntegrationFact]
    public async Task Cup_with_extra_time_and_shootout_completes_with_expected_winnerAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        var journey = await CompetitionJourneyClient.CreateAsync(client, "Cup", "Ants", "Bees", "Cats", "Dogs");
        var stageId = await journey.ConfigureStructureAsync(
            new ConfigureStructureRequest(StructureFormatKind.Cup, FirstRoundConfrontations: 2, RoundCount: 2));
        await journey.SetEveryTeamAsManualEntryAsync(stageId);

        string[] seeded = ["Ants", "Bees", "Cats", "Dogs"];
        for (var index = 0; index < seeded.Length; index++)
        {
            await journey.PutAsync(
                $"/api/stages/{stageId}/slots/S{index + 1}/assignment",
                new AssignEntryToSlotRequest(journey.Id(seeded[index]), null));
        }

        await ConfigureKnockoutAsync(journey, stageId);

        await journey.PostAsync($"/api/stages/{stageId}/prepare");
        await journey.PostAsync($"/api/competitions/{journey.CompetitionId}/prepare");
        await journey.PostAsync(
            $"/api/stages/{stageId}/matches/materialize-from-slots",
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));
        await journey.PostAsync($"/api/stages/{stageId}/start");
        await journey.PostAsync($"/api/competitions/{journey.CompetitionId}/start");

        var semiFinals = await journey.MatchesAsync(stageId);
        semiFinals.Should().HaveCount(2);

        // Ants need extra time against Bees; Cats win in normal time against Dogs.
        var antsSemi = semiFinals.Single(match => match.Home.DisplayName is "Ants" or "Bees");
        var antsAtHome = antsSemi.Home.DisplayName == "Ants";
        await journey.PlayAsync(
            antsSemi.MatchId,
            new FinishMatchRequest(
                ResultType.Played,
                antsAtHome ? 2 : 1,
                antsAtHome ? 1 : 2,
                ExtraTimePlayed: true));
        await journey.PlayAsync(
            [.. semiFinals.Where(match => match.MatchId != antsSemi.MatchId)],
            new Score("Cats", 1, 0, "Dogs"));

        var finalMatch = await AdvanceToFinalAsync(journey, stageId, semiFinals);
        new[] { finalMatch.Home.DisplayName, finalMatch.Away.DisplayName }.Should().BeEquivalentTo("Ants", "Cats");

        // 1-1 after extra time; Cats win the shootout 4-3.
        var catsAtHome = finalMatch.Home.DisplayName == "Cats";
        await journey.PlayAsync(
            finalMatch.MatchId,
            new FinishMatchRequest(
                ResultType.Played,
                1,
                1,
                ExtraTimePlayed: true,
                PenaltyShootoutHomeGoals: catsAtHome ? 4 : 3,
                PenaltyShootoutAwayGoals: catsAtHome ? 3 : 4));

        await journey.CompleteStageAsync(stageId);
        await journey.CompleteCompetitionAsync();

        await AssertOutcomeAsync(journey, "Cats", "Ants");
    }

    private static async Task MaterializeAndStartAsync(CompetitionJourneyClient journey, Guid stageId)
    {
        await journey.PostAsync($"/api/stages/{stageId}/prepare");
        await journey.PostAsync($"/api/competitions/{journey.CompetitionId}/prepare");
        await journey.PostAsync($"/api/stages/{stageId}/matches/materialize", HttpStatusCode.OK);
        await journey.PostAsync($"/api/stages/{stageId}/start");
        await journey.PostAsync($"/api/competitions/{journey.CompetitionId}/start");
    }

    private static async Task ConfigureKnockoutAsync(CompetitionJourneyClient journey, Guid stageId)
    {
        await journey.PutAsync(
            $"/api/stages/{stageId}/tie-format",
            new ReplaceStageDefaultTieFormatRequest(HasExtraTimeRule: true, HasPenaltyShootoutRule: true));
        var final = (await journey.StageAsync(stageId)).BracketPairs.Single(pair => pair.RoundNumber == 2);
        await journey.PutAsync(
            $"/api/stages/{stageId}/final-ranking-rules",
            new ReplaceStageFinalRankingRulesRequest(
            (await HostStageRulesHttpHelpers.ReadStageAsync(journey.Client, journey.CompetitionId, stageId)).FinalRankingRulesVersion,
            [
                new FinalRankingPathRequest(ProgressionOutcome.Winner, 1, final.PairKey),
                new FinalRankingPathRequest(ProgressionOutcome.Loser, 2, final.PairKey)
            ]));
    }

    private static async Task<MatchSummaryDto> AdvanceToFinalAsync(
        CompetitionJourneyClient journey,
        Guid stageId,
        IReadOnlyList<MatchSummaryDto> semiFinals)
    {
        foreach (var semiFinal in semiFinals)
        {
            await journey.PostAsync($"/api/stages/{stageId}/fixtures/{semiFinal.FixtureId}/apply-progression");
        }

        await journey.PostAsync(
            $"/api/stages/{stageId}/matches/materialize-from-slots",
            new MaterializeCupFromOccupiedSlotsRequest(PlanEntireRound: true));
        return (await journey.MatchesAsync(stageId))
            .Should().ContainSingle(match => match.Status == MatchStatus.Scheduled).Subject;
    }

    private static QualificationIntentRequest GroupPlace(
        int order,
        Guid groupId,
        int position,
        Guid destinationStageId,
        string slotKey) =>
        new(
            Guid.CreateVersion7(),
            order,
            QualificationIntentSourceKind.SingleGroup,
            position,
            position,
            destinationStageId,
            GroupId: groupId,
            DestinationSlotKeys: [slotKey]);

    private static void AssertStandings(ConsultationStandingTableDto table, params Row[] expected)
    {
        var rows = table.Rows
            .OrderBy(row => row.Position)
            .Select(row => new Row(
                row.DisplayName,
                row.Played,
                row.Wins,
                row.Draws,
                row.Losses,
                row.GoalsFor,
                row.GoalsAgainst,
                row.Points));
        rows.Should().Equal(expected);
    }

    private static async Task AssertOutcomeAsync(CompetitionJourneyClient journey, params string[] expected)
    {
        var overview = await journey.OverviewAsync();
        overview.Status.Should().Be(CompetitionStatus.Completed);
        overview.CompetitionOutcome.Should().NotBeNull();
        overview.CompetitionOutcome!.Places
            .OrderBy(place => place.Rank)
            .Select(place => place.DisplayName)
            .Should().Equal(expected);
    }

    private sealed record Row(
        string Team,
        int Played,
        int Wins,
        int Draws,
        int Losses,
        int GoalsFor,
        int GoalsAgainst,
        int Points);
}
