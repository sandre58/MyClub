// -----------------------------------------------------------------------
// <copyright file="StageScheduleConfiguration.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Converters;

namespace MyClub.PlayUp.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core mapping for the stage schedule aggregate (calendar placements), keyed by the stage identity.
/// </summary>
internal sealed class StageScheduleConfiguration : IEntityTypeConfiguration<StageSchedule>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<StageSchedule> builder)
    {
        builder.ToTable("stage_schedules");
        builder.HasKey(schedule => schedule.Id);

        builder.Property(schedule => schedule.Id)
            .HasColumnName("stage_id")
            .HasColumnType("uuid")
            .HasConversion(new GuidTypedIdConverter<StageId>());

        builder.Ignore(schedule => schedule.DomainEvents);

        builder.HasOne<Stage>()
            .WithOne()
            .HasForeignKey<StageSchedule>(schedule => schedule.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.OwnsMany(schedule => schedule.Placements, ConfigureMatchPlacements);
        builder.Navigation(schedule => schedule.Placements)
            .HasField("_placements")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureMatchPlacements(OwnedNavigationBuilder<StageSchedule, MatchPlacement> placements)
    {
        placements.ToTable("match_placements");
        placements.WithOwner().HasForeignKey("stage_id");
        placements.HasKey("stage_id", "MatchId");

        placements.Property(placement => placement.MatchId)
            .HasColumnName("match_id")
            .HasColumnType("uuid")
            .IsRequired()
            .HasConversion(new GuidTypedIdConverter<MatchId>());

        placements.Property(placement => placement.Start)
            .HasColumnName("start")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        placements.Property(placement => placement.ResourceId)
            .HasColumnName("resource_id")
            .HasColumnType("uuid")
            .IsRequired()
            .HasConversion(new GuidTypedIdConverter<ResourceId>());

        placements.HasOne<Match>()
            .WithMany()
            .HasForeignKey(placement => placement.MatchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
