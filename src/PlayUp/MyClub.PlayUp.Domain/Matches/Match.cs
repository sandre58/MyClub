// -----------------------------------------------------------------------
// <copyright file="Match.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches.Events;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Matches;

/// <summary>
/// Aggregate root for a sporting encounter between two competition entries.
/// </summary>
[DebuggerDisplay("{HomeEntryId} vs {AwayEntryId} ({Status})")]
public sealed partial class Match : AggregateRoot<MatchId>
{
    private readonly List<DeclaredParticipation> _declaredParticipations = [];
    private readonly List<RecordedDisciplinaryEvent> _recordedDisciplinaryEvents = [];
    private readonly List<RecordedGoal> _recordedGoals = [];
    private readonly List<RecordedSubstitution> _recordedSubstitutions = [];

    private Match(
        MatchId id,
        CompetitionId competitionId,
        StageId stageId,
        EntryId? homeEntryId,
        EntryId? awayEntryId)
        : base(id)
    {
        CompetitionId = competitionId;
        StageId = stageId;
        HomeEntryId = homeEntryId;
        AwayEntryId = awayEntryId;
        Status = MatchStatus.Scheduled;
    }

    /// <summary>
    /// Gets the owning competition identity (immutable).
    /// </summary>
    public CompetitionId CompetitionId { get; }

    /// <summary>
    /// Gets the stage identity (immutable).
    /// </summary>
    public StageId StageId { get; }

    /// <summary>
    /// Gets the home entry identity when known. A known side is not replaced here.
    /// </summary>
    public EntryId? HomeEntryId { get; private set; }

    /// <summary>
    /// Gets the away entry identity when known. A known side is not replaced here.
    /// </summary>
    public EntryId? AwayEntryId { get; private set; }

    /// <summary>
    /// Gets a value indicating whether both sides name an entry.
    /// </summary>
    public bool ParticipantsResolved => HomeEntryId is not null && AwayEntryId is not null;

    /// <summary>
    /// Gets the match lifecycle status.
    /// </summary>
    public MatchStatus Status { get; private set; }

    /// <summary>
    /// Gets the match result when finished; otherwise <see langword="null" />.
    /// </summary>
    public MatchResult? Result { get; private set; }

    /// <summary>
    /// Gets the observed Live running score when MyClub opened Live; otherwise <see langword="null" />.
    /// </summary>
    /// <remarks>
    /// Null means no Live was opened in Domain — not that the match was never played.
    /// Distinct from <see cref="MatchResult.Score"/>. Legitimate on Finished when the result was entered without Live.
    /// </remarks>
    public RunningScore? RunningScore { get; private set; }

    /// <summary>
    /// Gets a value indicating whether MyClub opened a Live for this match (<see cref="RunningScore"/> is not null).
    /// </summary>
    /// <remarks>
    /// Derived convenience only — not persisted. Means observed Live, not “the match was played in reality”.
    /// </remarks>
    public bool HasObservedLive => RunningScore is not null;

    /// <summary>
    /// Gets the declared composition for this match (not live on-field presence).
    /// </summary>
    public IReadOnlyList<DeclaredParticipation> DeclaredParticipations => _declaredParticipations.AsReadOnly();

    /// <summary>
    /// Gets the nominative goal attributions recorded on this match (distinct from running / official score).
    /// </summary>
    public IReadOnlyList<RecordedGoal> RecordedGoals => _recordedGoals.AsReadOnly();

    /// <summary>
    /// Gets the ordered substitution facts recorded on this match (distinct from declared composition).
    /// </summary>
    /// <remarks>
    /// Order is the business recording order preserved by the Domain and used to derive on-field presence.
    /// </remarks>
    public IReadOnlyList<RecordedSubstitution> RecordedSubstitutions => _recordedSubstitutions.AsReadOnly();

    /// <summary>
    /// Gets the disciplinary facts recorded on this match (no Domain consequences).
    /// </summary>
    public IReadOnlyList<RecordedDisciplinaryEvent> RecordedDisciplinaryEvents =>
        _recordedDisciplinaryEvents.AsReadOnly();

    /// <summary>
    /// Creates a new match in Scheduled status.
    /// </summary>
    /// <param name="competitionId">The competition identity.</param>
    /// <param name="stageId">The stage identity.</param>
    /// <param name="homeEntryId">The home entry identity, or null when that side is not yet known.</param>
    /// <param name="awayEntryId">The away entry identity, or null when that side is not yet known.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created match.</returns>
    public static Match Create(
        CompetitionId competitionId,
        StageId stageId,
        EntryId? homeEntryId,
        EntryId? awayEntryId,
        IClock clock) =>
        Create(competitionId, stageId, homeEntryId, awayEntryId, MatchId.New(), clock);

    /// <summary>
    /// Creates a new match in Scheduled status with an explicit identity.
    /// </summary>
    /// <param name="competitionId">The competition identity.</param>
    /// <param name="stageId">The stage identity.</param>
    /// <param name="homeEntryId">The home entry identity, or null when that side is not yet known.</param>
    /// <param name="awayEntryId">The away entry identity, or null when that side is not yet known.</param>
    /// <param name="id">The match identity (must not be empty).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created match.</returns>
    public static Match Create(
        CompetitionId competitionId,
        StageId stageId,
        EntryId? homeEntryId,
        EntryId? awayEntryId,
        MatchId id,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        if (homeEntryId is { } home && awayEntryId is { } away && home.Equals(away))
        {
            throw new DomainException(
                "Home and away entries must be different.",
                MatchErrorCodes.SameParticipant);
        }

        var match = new Match(id, competitionId, stageId, homeEntryId, awayEntryId);
        match.Raise(new MatchCreated(
            match.Id,
            competitionId,
            stageId,
            homeEntryId,
            awayEntryId,
            clock));
        return match;
    }

    /// <summary>
    /// Gets whether a known side names <paramref name="entryId" />. An unknown side does not.
    /// </summary>
    public bool Involves(EntryId entryId) =>
        (HomeEntryId is { } home && home.Equals(entryId))
        || (AwayEntryId is { } away && away.Equals(entryId));

    /// <summary>
    /// Removes the sheet data that belongs to one side: its declared participations and substitutions, the goals
    /// credited to it or scored/assisted by its players, and the disciplinary events of its players.
    /// The other side's data is kept.
    /// </summary>
    private void ClearSheetForSide(Side side)
    {
        var sideMembers = _declaredParticipations
            .Where(participation => participation.Side == side)
            .Select(participation => participation.Id)
            .ToHashSet();

        _declaredParticipations.RemoveAll(participation => participation.Side == side);
        _recordedSubstitutions.RemoveAll(substitution => substitution.Side == side);
        _recordedGoals.RemoveAll(goal =>
            goal.CreditedSide == side
            || sideMembers.Contains(goal.ScorerMemberId)
            || (goal.AssisterMemberId is { } assister && sideMembers.Contains(assister)));
        _recordedDisciplinaryEvents.RemoveAll(evt => sideMembers.Contains(evt.MemberId));
    }
}
