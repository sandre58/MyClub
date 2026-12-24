// -----------------------------------------------------------------------
// <copyright file="MediaPurgeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyClub.Media.Application;
using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;
using MyClub.Media.Infrastructure.Persistence;
using Xunit;

namespace MyClub.Media.Infrastructure.Tests;

[Trait("Category", "Integration")]
public sealed class MediaPurgeTests(MediaPostgresFixture fixture) : IClassFixture<MediaPostgresFixture>, IAsyncLifetime
{
    private static readonly TimeSpan Delay = TimeSpan.FromHours(24);

    private readonly ManualTimeProvider _time = new();

    public async Task InitializeAsync()
    {
        using var scope = fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MediaDbContext>().Set<MediaItem>().ExecuteDeleteAsync();
        foreach (var file in Directory.EnumerateFiles(fixture.StorageRoot))
        {
            File.Delete(file);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Purge_DeletesOnlyMediaUnreferencedForTheWholeDelayAsync()
    {
        var unused = await CreateAsync();
        var used = await CreateAsync();

        (await PurgeAsync(used)).DeletedMedia.Should().BeEmpty();
        _time.Advance(Delay - TimeSpan.FromMinutes(1));
        (await PurgeAsync(used)).DeletedMedia.Should().BeEmpty();
        _time.Advance(TimeSpan.FromMinutes(1));

        var result = await PurgeAsync(used);

        result.DeletedMedia.Should().Equal(unused.Id);
        result.Failures.Should().BeEmpty();
        (await ExistsAsync(unused.Id)).Should().BeFalse();
        File.Exists(PathOf(unused)).Should().BeFalse();
        (await ExistsAsync(used.Id)).Should().BeTrue();
        File.Exists(PathOf(used)).Should().BeTrue();
    }

    [Fact]
    public async Task Purge_CountsTheDelayFromTheRemovalOfTheReferenceAsync()
    {
        var logo = await CreateAsync();
        await PurgeAsync(logo);
        _time.Advance(Delay * 10);

        (await PurgeAsync()).DeletedMedia.Should().BeEmpty();
        _time.Advance(Delay);

        (await PurgeAsync()).DeletedMedia.Should().Equal(logo.Id);
    }

    [Fact]
    public async Task Claim_StartsTheDelayOverAsync()
    {
        var logo = await CreateAsync();
        await PurgeAsync();
        _time.Advance(Delay);

        (await ClaimAsync(logo.Id)).Should().BeTrue();

        (await PurgeAsync()).DeletedMedia.Should().BeEmpty();
        _time.Advance(Delay);
        (await PurgeAsync()).DeletedMedia.Should().Equal(logo.Id);
        (await ClaimAsync(logo.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task Deletion_RechecksTheMarkAfterAConcurrentClaimCommitsAsync()
    {
        var logo = await CreateAsync();
        await PurgeAsync();
        var cutoff = _time.GetUtcNow();
        using var claimScope = fixture.CreateScope();
        using var purgeScope = fixture.CreateScope();
        var claimContext = claimScope.ServiceProvider.GetRequiredService<MediaDbContext>();
        await using var transaction = await claimContext.Database.BeginTransactionAsync();
        (await claimScope.ServiceProvider.GetRequiredService<IMediaRetentionStore>()
            .ClaimAsync(new MediaId(logo.Id))).Should().BeTrue();

        // The row is locked by the claim: the deletion waits for the commit.
        var deletion = purgeScope.ServiceProvider.GetRequiredService<IMediaRetentionStore>()
            .DeleteIfExpiredAsync(new MediaId(logo.Id), cutoff);
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        deletion.IsCompleted.Should().BeFalse();
        await transaction.CommitAsync();

        (await deletion).Should().BeFalse();
        (await ExistsAsync(logo.Id)).Should().BeTrue();
    }

    [Fact]
    public async Task Purge_ContinuesPastAFileItCannotDeleteAndRetriesItLaterAsync()
    {
        var locked = await CreateAsync();
        var other = await CreateAsync();
        await PurgeAsync();
        _time.Advance(Delay);

        MediaPurgeResult result;
        using (var scope = fixture.CreateScope())
        {
            var services = scope.ServiceProvider;
            var service = new MediaRetentionService(
                services.GetRequiredService<IMediaRetentionStore>(),
                new FailingDeleteStorage(services.GetRequiredService<IMediaStorage>(), Path.GetFileName(PathOf(locked))),
                services.GetRequiredService<IMediaStorageInventory>(),
                _time);
            result = await service.PurgeAsync([], Delay);
        }

        result.DeletedMedia.Should().BeEquivalentTo([locked.Id, other.Id]);
        result.Failures.Should().ContainSingle().Which.StorageKey.Should().Be(Path.GetFileName(PathOf(locked)));
        File.Exists(PathOf(other)).Should().BeFalse();
        File.Exists(PathOf(locked)).Should().BeTrue();

        // A media must remain for the sweep of files without metadata to run.
        await CreateAsync();
        _time.Advance(TimeSpan.FromMinutes(1));
        (await PurgeAsync()).DeletedOrphanFiles.Should().Equal(Path.GetFileName(PathOf(locked)));
        File.Exists(PathOf(locked)).Should().BeFalse();
    }

    [Fact]
    public async Task Purge_DeletesOldMediaFilesWithoutMetadataOnlyAsync()
    {
        await CreateAsync();
        var oldOrphan = WriteFile($"{Guid.NewGuid():N}.png", _time.GetUtcNow() - Delay);
        var youngOrphan = WriteFile($"{Guid.NewGuid():N}.png", _time.GetUtcNow() - TimeSpan.FromHours(1));
        var foreignFile = WriteFile("notes.txt", _time.GetUtcNow() - (Delay * 2));

        var result = await PurgeAsync();

        result.DeletedOrphanFiles.Should().Equal(Path.GetFileName(oldOrphan));
        File.Exists(oldOrphan).Should().BeFalse();
        File.Exists(youngOrphan).Should().BeTrue();
        File.Exists(foreignFile).Should().BeTrue();
    }

    [Fact]
    public async Task Purge_KeepsFilesWhenThereIsNoMetadataAtAllAsync()
    {
        var file = WriteFile($"{Guid.NewGuid():N}.png", _time.GetUtcNow() - (Delay * 2));

        var result = await PurgeAsync();

        result.DeletedOrphanFiles.Should().BeEmpty();
        File.Exists(file).Should().BeTrue();
    }

    private string WriteFile(string name, DateTimeOffset lastWrite)
    {
        var path = Path.Combine(fixture.StorageRoot, name);
        File.WriteAllBytes(path, [1]);
        File.SetLastWriteTimeUtc(path, lastWrite.UtcDateTime);
        return path;
    }

    private string PathOf(MediaMetadataDto media) => Path.Combine(fixture.StorageRoot, $"{media.Id:N}.png");

    private async Task<MediaMetadataDto> CreateAsync()
    {
        var bytes = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        using var scope = fixture.CreateScope();
        using var content = new MemoryStream(bytes);
        return await scope.ServiceProvider.GetRequiredService<MediaService>()
            .CreateAsync(content, MediaContentTypes.Png, bytes.Length, "crest.png");
    }

    private async Task<MediaPurgeResult> PurgeAsync(params MediaMetadataDto[] referenced)
    {
        using var scope = fixture.CreateScope();
        return await CreateService(scope.ServiceProvider)
            .PurgeAsync([.. referenced.Select(media => new MediaId(media.Id))], Delay);
    }

    private async Task<bool> ClaimAsync(Guid id)
    {
        using var scope = fixture.CreateScope();
        return await CreateService(scope.ServiceProvider).ClaimAsync(new MediaId(id));
    }

    private async Task<bool> ExistsAsync(Guid id)
    {
        using var scope = fixture.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<MediaService>().ExistsAsync(new MediaId(id));
    }

    private MediaRetentionService CreateService(IServiceProvider services) =>
        new(
            services.GetRequiredService<IMediaRetentionStore>(),
            services.GetRequiredService<IMediaStorage>(),
            services.GetRequiredService<IMediaStorageInventory>(),
            _time);

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class FailingDeleteStorage(IMediaStorage inner, string failingKey) : IMediaStorage
    {
        public Task SaveAsync(string storageKey, Stream content, CancellationToken cancellationToken = default) =>
            inner.SaveAsync(storageKey, content, cancellationToken);

        public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default) =>
            inner.OpenReadAsync(storageKey, cancellationToken);

        public Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default) =>
            storageKey == failingKey
                ? throw new IOException("The file is in use.")
                : inner.DeleteAsync(storageKey, cancellationToken);
    }
}
