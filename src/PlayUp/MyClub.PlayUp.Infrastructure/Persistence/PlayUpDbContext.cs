// -----------------------------------------------------------------------
// <copyright file="PlayUpDbContext.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using Microsoft.EntityFrameworkCore;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Errors;
using MyClub.PlayUp.Infrastructure.Persistence.Locking;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;

namespace MyClub.PlayUp.Infrastructure.Persistence;

/// <summary>
/// Play'Up EF Core unit of work for Play'Up aggregate persistence.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="PlayUpDbContext"/> class.
/// </remarks>
/// <param name="options">The options for this context.</param>
/// <param name="lockOptions">Competition advisory lock timeout settings.</param>
/// <param name="outboxWriteScope">Optional scoped outbox write state.</param>
public sealed class PlayUpDbContext(
    DbContextOptions<PlayUpDbContext> options,
    PlayUpCompetitionLockOptions lockOptions,
    OutboxWriteScope? outboxWriteScope = null) : DbContext(options), IUnitOfWork
{
    private readonly OutboxWriteScope _outboxWriteScope = outboxWriteScope ?? new OutboxWriteScope();

    /// <inheritdoc />
    Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) => SaveChangesAsync(cancellationToken);

    /// <inheritdoc />
    void IUnitOfWork.ClearTrackedChanges() => ChangeTracker.Clear();

    /// <inheritdoc />
    async Task IUnitOfWork.ExecuteExclusiveAsync(
        CompetitionId competitionId,
        Func<CancellationToken, Task> write,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(write);
        _outboxWriteScope.ThrowIfFaulted();
        EnsureExclusiveWriteStartsUntracked();
        _outboxWriteScope.BeginExclusiveWrite(competitionId);
        try
        {
            if (!Database.IsRelational())
            {
                await write(cancellationToken).ConfigureAwait(false);
                return;
            }

            var transaction = await Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var lockTimeoutLiteral = lockOptions.ToPostgresLockTimeoutLiteral();
#pragma warning disable EF1002 // lock_timeout uses a validated millisecond literal only.
                await Database.ExecuteSqlRawAsync(
                    $"SET LOCAL lock_timeout = '{lockTimeoutLiteral}'",
                    cancellationToken).ConfigureAwait(false);
#pragma warning restore EF1002

                var key = CompetitionAdvisoryLock.Key(competitionId);
                try
                {
                    await Database.ExecuteSqlAsync(
                        $"SELECT pg_advisory_xact_lock({key})",
                        cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (CompetitionLockFailure.IsCompetitionLockContention(exception))
                {
                    throw CreateCompetitionLockTimeoutException(exception);
                }

                try
                {
                    await write(cancellationToken).ConfigureAwait(false);
                    await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (SlotEntryUniqueViolation.IsMatch(exception))
                {
                    throw CreateSlotEntryUniqueConflictException();
                }
                catch (Exception exception) when (GroupEntriesUniqueViolation.IsMatch(exception))
                {
                    throw new ApplicationFailureException(
                        "A group membership write conflicted with another writer on the same seat.",
                        ApplicationErrorCodes.GroupMembershipConflict);
                }
                catch (Exception exception) when (CompetitionLockFailure.IsCompetitionLockContention(exception))
                {
                    throw CreateCompetitionLockTimeoutException(exception);
                }
            }
            catch
            {
                _outboxWriteScope.Fault(this);
                throw;
            }
            finally
            {
                await transaction.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch
        {
            _outboxWriteScope.Fault(this);
            throw;
        }
        finally
        {
            _outboxWriteScope.EndExclusiveWrite();
        }
    }

    private static ApplicationFailureException CreateCompetitionLockTimeoutException(Exception innerException) =>
        new(
            "Another operation is in progress on this competition. Please try again shortly.",
            ApplicationErrorCodes.CompetitionLockTimeout,
            innerException);

    private static ApplicationFailureException CreateSlotEntryUniqueConflictException() =>
        new(
            "This team already occupies another place in the phase.",
            ApplicationErrorCodes.SlotEntryUniqueConflict);

    /// <inheritdoc />
    public override int SaveChanges()
    {
        _outboxWriteScope.ThrowIfFaulted();
        try
        {
            return base.SaveChanges();
        }
        catch (Exception exception) when (exception is not ApplicationFailureException &&
                                          SlotEntryUniqueViolation.IsMatch(exception))
        {
            throw CreateSlotEntryUniqueConflictException();
        }
        catch
        {
            _outboxWriteScope.Fault(this);
            throw;
        }
    }

    /// <inheritdoc />
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        _outboxWriteScope.ThrowIfFaulted();
        try
        {
            return await base.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not ApplicationFailureException &&
                                          SlotEntryUniqueViolation.IsMatch(exception))
        {
            throw CreateSlotEntryUniqueConflictException();
        }
        catch
        {
            _outboxWriteScope.Fault(this);
            throw;
        }
    }

    /// <summary>
    /// Competition and stage-scoped aggregates loaded before the lock stay the instances repositories return.
    /// The write must load them after the lock is held.
    /// </summary>
    private void EnsureExclusiveWriteStartsUntracked()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is Competition or Stage or StageDraws or StageSchedule or StageStandingPenalties or Match)
            {
                throw new InvalidOperationException(
                    "An exclusive competition write must load its aggregates inside the lock. A tracked competition, stage, stage draws, stage schedule, stage standing penalties, or match is already present.");
            }
        }
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PlayUpDbContext).Assembly);
}
