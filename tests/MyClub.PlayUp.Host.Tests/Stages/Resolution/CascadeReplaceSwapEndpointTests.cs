// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceSwapEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class CascadeReplaceSwapEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 5, 18, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Confirm_exchanges_two_qualified_teams_and_their_played_finalAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seeded = await SeedAsync(factory);

        using var client = factory.CreateClient();
        using var correct = await client.PutAsJsonAsync(
            $"/api/matches/{seeded.LeagueMatchId}/result",
            await CorrectionRequests.OfCurrentAsync(client, seeded.LeagueMatchId, new FinishMatchRequest(ResultType.Played, 0, 2)),
            HostJson.Options);
        correct.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var preview = await client.PostAsJsonAsync(
            $"/api/stages/{seeded.TerminalId}/resolution/cascade-preview",
            new CascadeReplacePreviewRequest(StructureResolutionOccupantTarget.Slot, seeded.FirstId, "Champ", null),
            HostJson.Options);
        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        var previewBody = await preview.Content.ReadFromJsonAsync<CascadeReplaceResponse>(HostJson.Options);
        previewBody.Should().NotBeNull();
        previewBody.PlayedMatches.Should().ContainSingle().Which.MatchId.Should().Be(seeded.FinalMatchId);

        using var confirm = await client.PostAsJsonAsync(
            $"/api/stages/{seeded.TerminalId}/resolution/cascade-replace",
            new CascadeReplaceConfirmRequest(
                StructureResolutionOccupantTarget.Slot,
                seeded.FirstId,
                "Champ",
                null,
                previewBody.VersionToken),
            HostJson.Options);
        confirm.StatusCode.Should().Be(HttpStatusCode.OK);

        using var scope = factory.Services.CreateScope();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var terminal = await stages.GetByIdReadOnlyAsync(new StageId(seeded.TerminalId), StageLoadProfile.Full);
        terminal.Should().NotBeNull();
        terminal.FindSlot("Champ")!.EntryId!.Value.Value.Should().Be(seeded.SecondId);
        terminal.FindSlot("Finalist")!.EntryId!.Value.Value.Should().Be(seeded.FirstId);
        terminal.CompositionEntries.Select(entry => entry.EntryId.Value)
            .Should().BeEquivalentTo([seeded.FirstId, seeded.SecondId]);

        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var final = await matches.GetByIdReadOnlyAsync(new MatchId(seeded.FinalMatchId));
        final.Should().NotBeNull();
        final.Status.Should().Be(MatchStatus.Scheduled);
        final.HomeEntryId!.Value.Value.Should().Be(seeded.SecondId);
        final.AwayEntryId!.Value.Value.Should().Be(seeded.FirstId);
    }

    private async Task<Seed> SeedAsync(PlayUpWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(
            new CompetitionName($"Cascade swap {Guid.NewGuid():N}"),
            SampleRegulations.Standard(),
            _clock);
        var first = competition.AddEntry(TeamId.New(), "Alpha", _clock);
        var second = competition.AddEntry(TeamId.New(), "Beta", _clock);
        competitions.Add(competition);

        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var terminal = Stage.Create(competition.Id, new StageName("Terminal"), SampleRegulations.Standard(), _clock);
        terminal.AddSlot("Champ");
        terminal.AddSlot("Finalist");
        competition.AddStage(terminal.Id, _clock);

        var leagueMatch = Match.Create(competition.Id, league.Id, first.Id, second.Id, _clock);
        leagueMatch.Start(_clock);
        leagueMatch.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        var standing = CalculateStanding.Execute(
            [first.Id, second.Id],
            [leagueMatch],
            league.Regulation.StandingRules!,
            []);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(terminal.Id, "Champ")),
                new QualificationPath(
                    2,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForSlot(terminal.Id, "Finalist"))
            ]),
            _clock);
        ApplyQualification.Execute(league, standing, [league, terminal], new Dictionary<StageId, StageStandingPenalties>(), _clock);

        var round = terminal.AddRound("Final", new TieFormat(TieFormat.SingleLeg, false), _clock);
        terminal.ReplaceBracketPairs([new BracketPair("P1", "Champ", "Finalist")]);
        var fixtureRow = terminal.AddFixture(round.Id, _clock, "Champ", "Finalist", "P1");
        var final = Match.Create(competition.Id, terminal.Id, first.Id, second.Id, _clock);
        terminal.AttachMatch(fixtureRow.Id, final.Id, 1, _clock);
        final.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);

        PrepareStage.Execute(league, new Dictionary<StageId, StageDraws>(), [league, terminal], _clock);
        league.Start(_clock, []);

        stages.Add(league);
        stages.Add(terminal);
        matches.Add(leagueMatch);
        matches.Add(final);
        await unitOfWork.SaveChangesAsync();
        return new Seed(terminal.Id.Value, leagueMatch.Id.Value, final.Id.Value, first.Id.Value, second.Id.Value);
    }

    private sealed record Seed(
        Guid TerminalId,
        Guid LeagueMatchId,
        Guid FinalMatchId,
        Guid FirstId,
        Guid SecondId);
}
