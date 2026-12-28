// -----------------------------------------------------------------------
// <copyright file="MediaPurgeHostTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MyClub.Media.Application;
using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;
using MyClub.Media.Infrastructure.DependencyInjection;
using MyClub.Media.Infrastructure.Persistence;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Host.Contracts;
using MyClub.PlayUp.Host.Hosting;
using Npgsql;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

[Collection("host-postgres-3")]
[Trait("Category", "Integration")]
public sealed class MediaPurgeHostTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Purge_KeepsCompetitionAndEntryLogosAcrossSeparateDatabasesAsync()
    {
        var mediaConnectionString = await CreateMediaDatabaseAsync();
        await using var factory = new PlayUpWebApplicationFactory(
            fixture.ConnectionString,
            mediaConnectionString: mediaConnectionString);
        await using var host = WithPurge(factory, enabled: false);
        using var client = host.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var competitionLogo = await UploadAsync(client);
        var entryLogo = await UploadAsync(client);
        var unused = await UploadAsync(client);
        (await SetLogoAsync(client, competitionId, competitionLogo)).Should().Be(HttpStatusCode.OK);
        using (var add = await client.PostAsJsonAsync(
                   $"/api/competitions/{competitionId}/entries",
                   new AddEntryRequest("Paris", ShortName: "PSG", LogoMediaId: entryLogo),
                   HostJson.Options))
        {
            add.EnsureSuccessStatusCode();
        }

        await MarkUnreferencedLongAgoAsync(host.Services, competitionLogo, entryLogo, unused);
        await PurgeAsync(host.Services);

        (await ContentStatusAsync(client, competitionLogo)).Should().Be(HttpStatusCode.OK);
        (await ContentStatusAsync(client, entryLogo)).Should().Be(HttpStatusCode.OK);
        (await ContentStatusAsync(client, unused)).Should().Be(HttpStatusCode.NotFound);
        File.Exists(Path.Combine(factory.MediaStorageRoot, $"{unused:N}.png")).Should().BeFalse();
    }

    [IntegrationFact]
    public async Task Purge_KeepsALogoAssignedWhileItRunsAsync()
    {
        var hook = new PurgeHook();
        await using var factory = new PlayUpWebApplicationFactory(
            fixture.ConnectionString,
            configureServices: services => DecorateRetentionStore(services, hook));
        await using var host = WithPurge(factory, enabled: false);
        using var client = host.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var logo = await UploadAsync(client);
        await MarkUnreferencedLongAgoAsync(host.Services, logo);

        // Runs after the references are read and the media is listed as expired, before its deletion.
        hook.LogoAssignmentFactory = factory;
        hook.LogoAssignmentCompetitionId = competitionId;
        hook.LogoAssignmentMediaId = logo;
        await PurgeAsync(host.Services);

        hook.LogoAssignmentResult.Should().Be(HttpStatusCode.OK);
        (await ContentStatusAsync(client, logo)).Should().Be(HttpStatusCode.OK);
    }

    [IntegrationFact]
    public async Task Assigning_a_purged_media_is_refusedAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        await using var host = WithPurge(factory, enabled: false);
        using var client = host.CreateClient();
        var competitionId = await CreateCompetitionAsync(client);
        var logo = await UploadAsync(client);
        await MarkUnreferencedLongAgoAsync(host.Services, logo);
        await PurgeAsync(host.Services);

        // The same refusal as for any unknown logo media.
        (await SetLogoAsync(client, competitionId, logo)).Should().Be(HttpStatusCode.BadRequest);
    }

    [IntegrationFact]
    public async Task Purge_RunsAtStartupOnMarksSavedBeforeTheRestartAsync()
    {
        await using var factory = new PlayUpWebApplicationFactory(fixture.ConnectionString);
        Guid logo;
        await using (var first = WithPurge(factory, enabled: false))
        {
            using var client = first.CreateClient();
            logo = await UploadAsync(client);
            await MarkUnreferencedLongAgoAsync(first.Services, logo);
        }

        await using var restarted = WithPurge(factory, enabled: true);
        using var restartedClient = restarted.CreateClient();

        var status = HttpStatusCode.OK;
        for (var attempt = 0; attempt < 100 && status == HttpStatusCode.OK; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100));
            status = await ContentStatusAsync(restartedClient, logo);
        }

        status.Should().Be(HttpStatusCode.NotFound);
    }

    [IntegrationFact]
    public async Task Purge_DeletesNothingWhenReferencesCannotBeReadAsync()
    {
        var unreachable = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = "missing_playup" };
        await using var factory = new PlayUpWebApplicationFactory(
            unreachable.ConnectionString,
            mediaConnectionString: fixture.ConnectionString);
        await using var host = WithPurge(factory, enabled: false);
        using var client = host.CreateClient();
        var logo = await UploadAsync(client);
        await MarkUnreferencedLongAgoAsync(host.Services, logo);

        var services = host.Services;
        var purge = () => PurgeAsync(services);

        await purge.Should().ThrowAsync<Exception>();
        (await ContentStatusAsync(client, logo)).Should().Be(HttpStatusCode.OK);
    }

    private static WebApplicationFactory<Program> WithPurge(PlayUpWebApplicationFactory factory, bool enabled) =>
        factory.WithWebHostBuilder(builder => builder.UseSetting("Media:Purge:Enabled", enabled ? "true" : "false"));

    private static async Task PurgeAsync(IServiceProvider services)
    {
        using var purge = new MediaPurgeHostedService(
            services.GetRequiredService<IServiceScopeFactory>(),
            new MediaPurgeOptions(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<MediaPurgeHostedService>.Instance);
        await purge.PurgeOnceAsync(CancellationToken.None);
    }

    private static async Task MarkUnreferencedLongAgoAsync(IServiceProvider services, params Guid[] ids)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MediaDbContext>();
        var longAgo = DateTimeOffset.UtcNow.AddDays(-3);
        foreach (var id in ids)
        {
            await context.Database.ExecuteSqlAsync(
                $"UPDATE media.media_items SET unreferenced_since = {longAgo} WHERE id = {id}");
        }
    }

    private async Task<string> CreateMediaDatabaseAsync()
    {
        var connectionString = fixture.ReserveDatabase();
        var services = new ServiceCollection();
        services.AddMediaInfrastructure(connectionString, Path.GetTempPath());
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MediaDbContext>().Database.MigrateAsync();
        return connectionString;
    }

    private static async Task<Guid> CreateCompetitionAsync(HttpClient client)
    {
        using var create = await client.PostAsJsonAsync(
            "/api/competitions",
            new CreateCompetitionRequest($"Purge {Guid.CreateVersion7():N}"),
            HostJson.Options);
        create.EnsureSuccessStatusCode();
        return (await create.Content.ReadFromJsonAsync<WorkspaceSummaryDto>(HostJson.Options))!.Id;
    }

    private static async Task<HttpStatusCode> SetLogoAsync(HttpClient client, Guid competitionId, Guid logo)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/competitions/{competitionId}/presentation",
            new UpdateCompetitionPresentationRequest("PRG", logo),
            HostJson.Options);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> ContentStatusAsync(HttpClient client, Guid logo)
    {
        using var response = await client.GetAsync($"/api/media/{logo}/content");
        return response.StatusCode;
    }

    private static async Task<Guid> UploadAsync(HttpClient client)
    {
        var bytes = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", "crest.png");
        using var response = await client.PostAsync("/api/media", form);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<MediaMetadataDto>(HostJson.Options))!.Id;
    }

    private static void DecorateRetentionStore(IServiceCollection services, PurgeHook hook)
    {
        var implementation = services.Single(service => service.ServiceType == typeof(IMediaRetentionStore))
            .ImplementationType!;
        services.RemoveAll<IMediaRetentionStore>();
        services.AddScoped<IMediaRetentionStore>(provider => new HookedRetentionStore(
            (IMediaRetentionStore)ActivatorUtilities.CreateInstance(provider, implementation),
            hook));
    }

    private sealed class PurgeHook
    {
        public PlayUpWebApplicationFactory? LogoAssignmentFactory { get; set; }

        public Guid? LogoAssignmentCompetitionId { get; set; }

        public Guid? LogoAssignmentMediaId { get; set; }

        public HttpStatusCode? LogoAssignmentResult { get; set; }
    }

    private sealed class HookedRetentionStore(IMediaRetentionStore inner, PurgeHook hook) : IMediaRetentionStore
    {
        public Task<bool> Claim(MediaId id, CancellationToken cancellationToken = default) =>
            inner.Claim(id, cancellationToken);

        public Task Mark(
            IReadOnlyCollection<MediaId> referenced,
            DateTimeOffset now,
            CancellationToken cancellationToken = default) =>
            inner.Mark(referenced, now, cancellationToken);

        public async Task<IReadOnlyList<ExpiredMedia>> ListExpiredAsync(
            DateTimeOffset cutoff,
            CancellationToken cancellationToken = default)
        {
            var expired = await inner.ListExpiredAsync(cutoff, cancellationToken);
            if (hook.LogoAssignmentFactory is not { } assignmentFactory || hook is not
                    { LogoAssignmentCompetitionId: { } competitionId, LogoAssignmentMediaId: { } logoId })
            {
                return expired;
            }

            using var hookClient = assignmentFactory.CreateClient();
            hook.LogoAssignmentResult = await SetLogoAsync(hookClient, competitionId, logoId);

            return expired;
        }

        public Task<bool> DeleteIfExpired(
            MediaId id,
            DateTimeOffset cutoff,
            CancellationToken cancellationToken = default) => inner.DeleteIfExpired(id, cutoff, cancellationToken);

        public Task<IReadOnlyCollection<string>> ListStorageKeys(CancellationToken cancellationToken = default) => inner.ListStorageKeys(cancellationToken);
    }
}
