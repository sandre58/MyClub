// -----------------------------------------------------------------------
// <copyright file="RequestScopedUnitOfWork.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Development.Runtime;

/// <summary>
/// Gives each locked write of a seed the fresh tracking an HTTP request has.
/// </summary>
/// <remarks>
/// Over HTTP each use case runs in its own scope, so its locked write starts with nothing tracked, as
/// <see cref="IUnitOfWork.ExecuteExclusiveAsync"/> requires. A seed chains many use cases in one scope: the
/// stages and matches one write loads would still be tracked when the next one starts, and the write would be
/// refused. Clearing the tracker before and after each locked write keeps the seed on the HTTP contract.
/// </remarks>
/// <param name="inner">The scope's unit of work.</param>
public sealed class RequestScopedUnitOfWork(IUnitOfWork inner) : IUnitOfWork
{
    private readonly IUnitOfWork _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    /// <inheritdoc />
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _inner.SaveChangesAsync(cancellationToken);

    /// <inheritdoc />
    public void ClearTrackedChanges() => _inner.ClearTrackedChanges();

    /// <inheritdoc />
    public async Task ExecuteExclusiveAsync(
        CompetitionId competitionId,
        Func<CancellationToken, Task> write,
        CancellationToken cancellationToken = default)
    {
        _inner.ClearTrackedChanges();
        try
        {
            await _inner.ExecuteExclusiveAsync(competitionId, write, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // End of the "request": nothing it loaded outlives it.
            _inner.ClearTrackedChanges();
        }
    }
}
