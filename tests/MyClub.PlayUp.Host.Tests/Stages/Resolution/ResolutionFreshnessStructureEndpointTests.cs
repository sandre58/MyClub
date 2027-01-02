// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessStructureEndpointTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Tests.Support;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-2")]
[Trait("Category", "Integration")]
public sealed class ResolutionFreshnessStructureEndpointTests(HostPostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 30, 20, 0, 0, TimeSpan.Zero));

    [IntegrationFact]
    public async Task Structure_reports_current_then_stale_after_score_correctionAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seeded = await SeedAppliedQualificationAsync(factory, startLeague: true);

        using var client = factory.CreateClient();
        var before = await ReadOccupantsAsync(client, seeded.CompetitionId, "Terminal");
        before.Should().NotBeEmpty();
        before.Should().OnlyContain(occupant =>
            occupant.State == StructureResolutionFreshness.AJour
            && occupant.ProvenanceKind == ResolutionProvenanceKind.Qualification);

        using var correct = await client.PutAsJsonAsync(
            $"/api/matches/{seeded.MatchId.Value}/result",
            await CorrectionRequests.OfCurrentAsync(client, seeded.MatchId.Value, new FinishMatchRequest(ResultType.Played, 0, 2)),
            HostJson.Options);
        correct.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var after = await ReadOccupantsAsync(client, seeded.CompetitionId, "Terminal");
        after.Should().Contain(occupant =>
            occupant.Target == StructureResolutionOccupantTarget.Slot
            && occupant.EntryId == seeded.QualifierId
            && occupant.State == StructureResolutionFreshness.Perime
            && occupant.StalenessCause == StructureResolutionStalenessCause.ResultatAmont
            && occupant.CascadeReplaceable
            && occupant.UpstreamStageId == seeded.LeagueId
            && occupant.IndeterminacyCause == null);

        using var attentionResponse = await client.GetAsync(
            $"/api/competitions/{seeded.CompetitionId}/attention");
        attentionResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var attention = await attentionResponse.Content.ReadFromJsonAsync<NeedsAttentionDto>(HostJson.Options);
        attention.Should().NotBeNull();
        attention.Items.Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceResolutionPerime
            && item.Severity == NeedsAttentionAssembler.SeverityWarning
            && item.TargetId == seeded.TerminalId.ToString());
        attention.Items.Should().NotContain(item =>
            item.Source == NeedsAttentionAssembler.SourceResolutionIndetermine);
    }

    [IntegrationFact]
    public async Task Structure_reports_rule_staleness_after_running_qualification_replaceAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        var seeded = await SeedAppliedQualificationAsync(factory, startLeague: true);

        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync(
            $"/api/stages/{seeded.LeagueId}/qualification-rules",
            new ReplaceStageQualificationRulesRequest(
            await HostStageRulesHttpHelpers.QualificationVersionAsync(factory, seeded.LeagueId),
            [
                new QualificationIntentRequest(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    2,
                    2,
                    seeded.TerminalId,
                    DestinationSlotKeys: ["Champ"])
            ]),
            HostJson.Options);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var occupants = await ReadOccupantsAsync(client, seeded.CompetitionId, "Terminal");
        occupants.Should().Contain(occupant =>
            occupant.Target == StructureResolutionOccupantTarget.Slot
            && occupant.EntryId == seeded.QualifierId
            && occupant.State == StructureResolutionFreshness.Perime
            && occupant.StalenessCause == StructureResolutionStalenessCause.RegleQualification
            && occupant.CascadeReplaceable);
    }

    private async Task<Seed> SeedAppliedQualificationAsync(PlayUpWebApplicationFactory factory, bool startLeague)
    {
        using var scope = factory.Services.CreateScope();
        var competitions = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var stages = scope.ServiceProvider.GetRequiredService<IStageRepository>();
        var matches = scope.ServiceProvider.GetRequiredService<IMatchRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(
            new CompetitionName($"Freshness {Guid.NewGuid():N}"),
            SampleRegulations.Standard(),
            _clock);
        var home = competition.AddEntry(TeamId.New(), "Alpha", _clock);
        var away = competition.AddEntry(TeamId.New(), "Beta", _clock);
        competitions.Add(competition);

        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var terminal = Stage.Create(competition.Id, new StageName("Terminal"), SampleRegulations.Standard(), _clock);
        terminal.AddSlot("Champ");
        competition.AddStage(terminal.Id, _clock);

        var match = Match.Create(competition.Id, league.Id, home.Id, away.Id, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        var standing = CalculateStanding.Execute(
            [home.Id, away.Id],
            [match],
            league.Regulation.StandingRules!,
            []);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(terminal.Id, "Champ"))
            ]),
            _clock);
        ApplyQualification.Execute(league, standing, [league, terminal], new Dictionary<StageId, StageStandingPenalties>(), _clock);
        if (startLeague)
        {
            PrepareStage.Execute(league, new Dictionary<StageId, StageDraws>(), [league, terminal], _clock);
            league.Start(_clock, []);
        }

        stages.Add(league);
        stages.Add(terminal);
        matches.Add(match);
        await unitOfWork.SaveChangesAsync();
        return new Seed(competition.Id.Value, league.Id.Value, terminal.Id.Value, match.Id, home.Id.Value);
    }

    private static async Task<IReadOnlyList<StructureResolutionOccupantDto>> ReadOccupantsAsync(
        HttpClient client,
        Guid competitionId,
        string stageName)
    {
        using var response = await client.GetAsync($"/api/competitions/{competitionId}/structure");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = await response.Content.ReadFromJsonAsync<StructureViewDto>(HostJson.Options);
        view.Should().NotBeNull();
        var stage = view.Stages.Should().ContainSingle(candidate => candidate.Name == stageName).Subject;
        return stage.ResolutionOccupants ?? [];
    }

    private sealed record Seed(
        Guid CompetitionId,
        Guid LeagueId,
        Guid TerminalId,
        MatchId MatchId,
        Guid QualifierId);
}
