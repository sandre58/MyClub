// -----------------------------------------------------------------------
// <copyright file="CompetitionSplitQueryPersistenceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Infrastructure.DependencyInjection;
using MyClub.PlayUp.Infrastructure.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence;

/// <summary>
/// Guards competition loads: rosters are read apart from competition columns, and not at all for the list.
/// </summary>
[Collection("postgres")]
[Trait("Category", "Integration")]
public sealed class CompetitionSplitQueryPersistenceTests(PostgresFixture fixture)
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));

    [IntegrationTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetById_reads_rosters_apart_from_competition_columns_and_keeps_orderAsync(bool forUpdate)
    {
        var competitionId = await SeedTwoEntriesWithMembersAsync();
        var commands = new CommandRecorder();

        using var provider = new ServiceCollection()
            .AddPlayUpInfrastructure(fixture.ConnectionString, options => options.AddInterceptors(commands))
            .BuildServiceProvider();
        using var scope = provider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();

        var loaded = forUpdate
            ? await repository.GetByIdForUpdateAsync(competitionId)
            : await repository.GetByIdReadOnlyAsync(competitionId);

        loaded!.Entries.Select(entry => entry.DisplayName).Should().Equal("Lions", "Tigers");
        loaded.Entries[0].DeclaredMembers.Select(member => member.DisplayName).Should().Equal("Zoe", "Alex");
        loaded.Entries[1].DeclaredMembers.Select(member => member.DisplayName).Should().Equal("Mia", "Ben");
        commands.Texts.Should().Contain(text => text.Contains("competition_entry_declared_members", StringComparison.Ordinal));
        commands.Texts
            .Where(text => text.Contains("competition_entry_declared_members", StringComparison.Ordinal))
            .Should().NotContain(text => text.Contains("regulation", StringComparison.Ordinal));
    }

    [IntegrationFact]
    public async Task ListRows_returns_competitions_without_reading_entries_or_rostersAsync()
    {
        var competitionId = await SeedTwoEntriesWithMembersAsync();
        var commands = new CommandRecorder();

        using var provider = new ServiceCollection()
            .AddPlayUpInfrastructure(fixture.ConnectionString, options => options.AddInterceptors(commands))
            .BuildServiceProvider();
        using var scope = provider.CreateScope();

        var rows = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListRowsAsync();

        rows.Should().Contain(row => row.Id == competitionId && row.Name.Value == "Rosters");
        commands.Texts.Should().ContainSingle()
            .Which.Should().NotContain("competition_entries").And.NotContain("competition_entry_declared_members");
    }

    [IntegrationFact]
    public async Task ListRows_maps_optional_fields_and_orders_by_name_ignoring_caseAsync()
    {
        var prefix = $"Order {Guid.NewGuid():N}";
        var start = new DateTimeOffset(2027, 1, 9, 0, 0, 0, TimeSpan.Zero);
        var end = new DateTimeOffset(2027, 6, 12, 0, 0, 0, TimeSpan.Zero);
        var logo = LogoMediaId.Create(Guid.NewGuid());
        var second = Competition.Create(new CompetitionName($"{prefix} B"), SampleRegulations.Standard(), _clock);
        var first = Competition.Create(new CompetitionName($"{prefix} a"), SampleRegulations.Standard(), _clock);
        first.UpdatePresentation(ShortName.Create("ABC"), logo, _clock);
        first.SetSchedule(start, end, _clock);

        using (var seedScope = fixture.CreateScope())
        {
            var seed = seedScope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
            seed.Add(second);
            seed.Add(first);
            await seedScope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using var scope = fixture.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<ICompetitionRepository>().ListRowsAsync();

        var seeded = rows.Where(row => row.Name.Value.StartsWith(prefix, StringComparison.Ordinal)).ToList();
        seeded.Select(row => row.Id).Should().Equal(first.Id, second.Id);
        seeded[0].ShortName.Should().Be(first.ShortName);
        seeded[0].LogoMediaId.Should().Be(logo);
        seeded[0].ScheduledStart.Should().Be(start);
        seeded[0].ScheduledEnd.Should().Be(end);
    }

    private async Task<CompetitionId> SeedTwoEntriesWithMembersAsync()
    {
        using var scope = fixture.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ICompetitionRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var competition = Competition.Create(new CompetitionName("Rosters"), SampleRegulations.Standard(), _clock);

        // Identities descend while the persisted order ascends, so key order cannot pass for the persisted one.
        var ids = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).OrderByDescending(id => id.ToString(), StringComparer.Ordinal).ToArray();
        var lions = competition.AddEntry(TeamId.New(), "Lions", new EntryId(ids[0]), _clock);
        var tigers = competition.AddEntry(TeamId.New(), "Tigers", new EntryId(ids[1]), _clock);
        competition.AddDeclaredMember(lions.Id, "Zoe", DeclaredMemberRole.Player, new MemberId(ids[2]), _clock);
        competition.AddDeclaredMember(lions.Id, "Alex", DeclaredMemberRole.Staff, new MemberId(ids[3]), _clock);
        competition.AddDeclaredMember(tigers.Id, "Mia", DeclaredMemberRole.Player, new MemberId(ids[4]), _clock);
        competition.AddDeclaredMember(tigers.Id, "Ben", DeclaredMemberRole.Player, new MemberId(ids[5]), _clock);

        repository.Add(competition);
        await unitOfWork.SaveChangesAsync();
        return competition.Id;
    }

    private sealed class CommandRecorder : DbCommandInterceptor
    {
        public List<string> Texts { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Texts.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
