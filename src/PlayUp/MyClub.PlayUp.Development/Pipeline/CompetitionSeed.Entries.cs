// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.Entries.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Generators;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Development.Pipeline;

public sealed partial class CompetitionSeed
{
    /// <summary>
    /// Declares a generated squad (players + staff) on every entry without members
    /// (one <c>AddDeclaredMembers</c> per entry: the whole squad in one write).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddRostersAsync(CancellationToken cancellationToken = default)
    {
        var entries = await EntriesInRegistrationOrderAsync(cancellationToken).ConfigureAwait(false);
        for (var teamIndex = 0; teamIndex < entries.Count; teamIndex++)
        {
            var entry = entries[teamIndex];
            if (entry.DeclaredMembers.Count > 0)
            {
                continue;
            }

            DeclaredMemberSpec[] squad =
            [
                .. SquadGenerator.ForTeam(teamIndex, entry.DisplayName)
                    .Select(member => new DeclaredMemberSpec(member.DisplayName, member.Role))
            ];
            await _useCases.AddDeclaredMembersAsync(Id, entry.Id, squad, cancellationToken).ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Withdraws (forfait) <paramref name="entryId" />.</summary>
    /// <param name="entryId">Entry to withdraw.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> WithdrawEntryAsync(EntryId entryId,
        CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.WithdrawEntryAsync(Id, entryId, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Withdraws (forfait) the entry registered at <paramref name="registrationIndex" />.</summary>
    /// <param name="registrationIndex">0-based registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> WithdrawEntryAsync(
        int registrationIndex,
        CancellationToken cancellationToken = default)
    {
        var entries = await EntriesInRegistrationOrderAsync(cancellationToken).ConfigureAwait(false);
        Tick(TimeSpan.FromHours(1));
        await _useCases.WithdrawEntryAsync(Id, entries[registrationIndex].Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Registers <paramref name="count" /> teams named from <paramref name="source" />: dataset rows bring their
    /// short name, logo and colours (<c>AddEntry</c>).
    /// </summary>
    /// <param name="count">Teams to add.</param>
    /// <param name="source">Name source.</param>
    /// <param name="datasetKey">Dataset competition key when <paramref name="source" /> is a dataset.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddTeamsAsync(
        int count,
        TeamNameSource source,
        string? datasetKey,
        CancellationToken cancellationToken = default)
    {
        if (source != TeamNameSource.Dataset)
        {
            return await AddTeamsAsync(count, cancellationToken).ConfigureAwait(false);
        }

        for (var i = 0; i < count; i++)
        {
            Tick(TimeSpan.FromMinutes(5));
            var index = _registered.Count;
            var logoAsset = TeamNameGenerator.ResolveLogoAsset(source, datasetKey, _context.Datasets, index);
            var logo = await _context.Logos.GetOrImportAsync(logoAsset, cancellationToken).ConfigureAwait(false);
            var (name, presentation) =
                TeamNameGenerator.CreatePresentation(index, source, datasetKey, _context.Datasets, logo);
            await _useCases.AddEntryAsync(
                    Id,
                    name,
                    shortName: presentation.ShortName.Value,
                    logoMediaId: presentation.LogoMediaId?.Value,
                    primaryColor: presentation.PrimaryColor?.Value,
                    secondaryColor: presentation.SecondaryColor?.Value,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
            _registered.Add(competition.Entries.Select(entry => entry.Id).Except(_registered).Single());
        }

        return this;
    }

    /// <summary>Registers <paramref name="count" /> generated teams (one <c>AddEntry</c> each).</summary>
    /// <param name="count">Number of teams.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddTeamsAsync(int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        for (var i = 0; i < count; i++)
        {
            Tick(TimeSpan.FromMinutes(5));
            await _useCases.AddEntryAsync(
                    Id,
                    TeamNameGenerator.Create(_registered.Count),
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            // Product ids are not ordered within a millisecond: remember registration order explicitly.
            var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
            _registered.Add(competition.Entries.Select(entry => entry.Id).Except(_registered).Single());
        }

        return this;
    }

    /// <summary>Registers teams with the given display names (one <c>AddEntry</c> each).</summary>
    /// <param name="displayNames">Entry display names in registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddNamedTeamsAsync(
        IReadOnlyList<string> displayNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(displayNames);
        foreach (var name in displayNames)
        {
            Tick(TimeSpan.FromMinutes(5));
            await _useCases.AddEntryAsync(Id, name, cancellationToken: cancellationToken).ConfigureAwait(false);
            var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
            _registered.Add(competition.Entries.Select(entry => entry.Id).Except(_registered).Single());
        }

        return this;
    }
}
