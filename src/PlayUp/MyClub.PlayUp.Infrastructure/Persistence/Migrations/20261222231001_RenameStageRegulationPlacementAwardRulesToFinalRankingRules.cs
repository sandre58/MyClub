// -----------------------------------------------------------------------
// <copyright file="20261222231001_RenameStageRegulationPlacementAwardRulesToFinalRankingRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyClub.PlayUp.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222231001_RenameStageRegulationPlacementAwardRulesToFinalRankingRules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE stages
            SET stage_regulation = (stage_regulation::jsonb - 'PlacementAwardRules')
                || jsonb_build_object(
                    'FinalRankingRules',
                    stage_regulation::jsonb -> 'PlacementAwardRules')
            WHERE stage_regulation IS NOT NULL
              AND stage_regulation::jsonb ? 'PlacementAwardRules'
              AND NOT (stage_regulation::jsonb ? 'FinalRankingRules');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE stages
            SET stage_regulation = (stage_regulation::jsonb - 'FinalRankingRules')
                || jsonb_build_object(
                    'PlacementAwardRules',
                    stage_regulation::jsonb -> 'FinalRankingRules')
            WHERE stage_regulation IS NOT NULL
              AND stage_regulation::jsonb ? 'FinalRankingRules'
              AND NOT (stage_regulation::jsonb ? 'PlacementAwardRules');
            """);
    }
}