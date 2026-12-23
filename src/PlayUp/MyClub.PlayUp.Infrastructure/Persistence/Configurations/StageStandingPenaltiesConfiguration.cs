// -----------------------------------------------------------------------
// <copyright file="StageStandingPenaltiesConfiguration.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Converters;

namespace MyClub.PlayUp.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core mapping for the stage standing penalties aggregate, keyed by the stage identity.
/// </summary>
internal sealed class StageStandingPenaltiesConfiguration : IEntityTypeConfiguration<StageStandingPenalties>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<StageStandingPenalties> builder)
    {
        builder.ToTable("stage_standing_penalties");
        builder.HasKey(penalties => penalties.Id);

        builder.Property(penalties => penalties.Id)
            .HasColumnName("stage_id")
            .HasColumnType("uuid")
            .HasConversion(new GuidTypedIdConverter<StageId>());

        builder.Ignore(penalties => penalties.DomainEvents);

        builder.HasOne<Stage>()
            .WithOne()
            .HasForeignKey<StageStandingPenalties>(penalties => penalties.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(penalties => penalties.Penalties)
            .WithOne()
            .HasForeignKey("stage_id")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(penalties => penalties.Penalties)
            .HasField("_penalties")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
