// -----------------------------------------------------------------------
// <copyright file="SlotEntryUniqueViolation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Npgsql;

namespace MyClub.PlayUp.Infrastructure.Persistence.Errors;

/// <summary>
/// Detects a PostgreSQL unique violation (23505) on slot entry-occupancy constraints.
/// Other constraints on <c>slots</c>, including the primary key, are left untouched.
/// </summary>
internal static class SlotEntryUniqueViolation
{
    private const string StageEntryGroupConstraint = "AK_slots_stage_entry_group";

    private const string LegacyStageEntryConstraint = "AK_slots_stage_id_entry_id";

    internal static bool IsMatch(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, TableName: null or "slots" } postgres
                && (string.Equals(postgres.ConstraintName, StageEntryGroupConstraint, StringComparison.Ordinal)
                    || string.Equals(postgres.ConstraintName, LegacyStageEntryConstraint, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }
}
