// -----------------------------------------------------------------------
// <copyright file="StageDrawsConfiguration.cs" company="Stéphane ANDRE">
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
/// EF Core mapping for the stage draws aggregate.
/// </summary>
internal sealed class StageDrawsConfiguration : IEntityTypeConfiguration<StageDraws>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<StageDraws> builder)
    {
        builder.ToTable("stage_draws");
        builder.HasKey(draws => draws.Id);

        builder.Property(draws => draws.Id)
            .HasColumnName("stage_id")
            .HasColumnType("uuid")
            .HasConversion(new GuidTypedIdConverter<StageId>());

        builder.Ignore(draws => draws.DomainEvents);

        builder.HasOne<Stage>()
            .WithOne()
            .HasForeignKey<StageDraws>(draws => draws.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(draws => draws.Draws)
            .WithOne()
            .HasForeignKey("stage_id")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(draws => draws.Draws)
            .HasField("_draws")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
