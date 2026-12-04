// -----------------------------------------------------------------------
// <copyright file="LegacyPersistenceSqlSeed.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence;
using MyClub.PlayUp.Infrastructure.Persistence.Converters;
using MyClub.PlayUp.Infrastructure.Tests.Common;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

/// <summary>
/// Inserts rows using SQL against a schema before the current EF model (no cup_shape, etc.).
/// </summary>
internal static class LegacyPersistenceSqlSeed
{
    internal sealed record SeedResult(
        CompetitionId CompetitionId,
        MatchId MatchId,
        EntryId HomeEntryId,
        EntryId AwayEntryId);

    internal static async Task<SeedResult> SeedScheduledMatchAsync(PlayUpDbContext context)
    {
        var competitionId = CompetitionId.New();
        var stageId = StageId.New();
        var matchId = MatchId.New();
        var homeEntryId = EntryId.New();
        var awayEntryId = EntryId.New();
        var homeTeamId = TeamId.New();
        var awayTeamId = TeamId.New();

        var regulationJson = RegulationJson.Serialize(SampleRegulations.Standard());
        var stageRegulation = StageRegulation.MaterializeFrom(SampleRegulations.Standard(), isClassifyingPhase: false);
        var stageRegulationJson = StageRegulationJson.Serialize(stageRegulation);
        var defaultsJson = DefaultsBindingJson.Serialize(DefaultsBinding.AllBound(isClassifyingPhase: false));

        await context.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO competitions (id, name, regulation, status)
                VALUES ({competitionId.Value}, 'Legacy', {regulationJson}::jsonb, {(int)CompetitionStatus.Draft});
                INSERT INTO competition_entries (
                    id, competition_id, team_id, display_name, status, sort_order)
                VALUES
                    ({homeEntryId.Value}, {competitionId.Value}, {homeTeamId.Value}, 'Alpha', 0, 0),
                    ({awayEntryId.Value}, {competitionId.Value}, {awayTeamId.Value}, 'Beta', 0, 1);
                INSERT INTO stages (
                    id, competition_id, name, status, match_generation_format, stage_regulation, defaults_binding)
                VALUES (
                    {stageId.Value},
                    {competitionId.Value},
                    'Cup',
                    {(int)StageStatus.Draft},
                    {(int)MatchGenerationFormat.SingleRoundRobin},
                    {stageRegulationJson}::jsonb,
                    {defaultsJson}::jsonb);
                INSERT INTO competition_stage_refs (competition_id, stage_id, sort_order)
                VALUES ({competitionId.Value}, {stageId.Value}, 0);
                INSERT INTO matches (
                    id, competition_id, stage_id, home_entry_id, away_entry_id, status)
                VALUES (
                    {matchId.Value},
                    {competitionId.Value},
                    {stageId.Value},
                    {homeEntryId.Value},
                    {awayEntryId.Value},
                    {(int)MatchStatus.Scheduled});
                """)
            .ConfigureAwait(false);

        return new SeedResult(competitionId, matchId, homeEntryId, awayEntryId);
    }
}
