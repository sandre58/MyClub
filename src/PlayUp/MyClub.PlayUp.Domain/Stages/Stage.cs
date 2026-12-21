// -----------------------------------------------------------------------
// <copyright file="Stage.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Aggregate root for a competition phase: lifecycle, structure, and materialized regulation.
/// </summary>
[DebuggerDisplay("{Name} ({Status})")]
public sealed partial class Stage : AggregateRoot<StageId>
{
    private readonly List<Group> _groups = [];
    private readonly List<Round> _rounds = [];
    private readonly List<Matchday> _matchdays = [];
    private readonly List<Slot> _slots = [];
    private readonly List<BracketPair> _bracketPairs = [];
    private readonly List<DirectAssignment> _directAssignments = [];
    private readonly List<CompositionEntry> _affectationAuthoring = [];
    private readonly List<CompositionEntry> _compositionEntries = [];
    private readonly List<FormPathResolution> _formPathResolutions = [];
    private readonly List<GroupResolutionProvenance> _groupResolutionProvenances = [];
    private readonly List<Draw> _draws = [];
    private readonly List<Penalty> _penalties = [];
    private readonly List<MatchPlacement> _matchPlacements = [];
    private readonly List<SwissBye> _swissByeHistory = [];
    private readonly Dictionary<string, HashSet<StageId>> _inboundProgressionSourceStageIds = new(StringComparer.Ordinal);

    private Stage(
        StageId id,
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        DefaultsBinding defaultsBinding)
        : base(id)
    {
        CompetitionId = competitionId;
        Name = name;
        Regulation = regulation;
        DefaultsBinding = defaultsBinding;
        Status = StageStatus.Draft;
        MatchGenerationFormat = MatchGenerationFormat.SingleRoundRobin;
    }

    /// <summary>
    /// Gets the owning competition identity (immutable).
    /// </summary>
    public CompetitionId CompetitionId { get; }

    /// <summary>
    /// Gets the stage name.
    /// </summary>
    public StageName Name { get; private set; }

    /// <summary>
    /// Gets the materialized stage regulation (independent from the competition regulation).
    /// </summary>
    public StageRegulation Regulation { get; private set; }

    /// <summary>
    /// Gets which heritable regulation parts still follow Competition defaults.
    /// </summary>
    public DefaultsBinding DefaultsBinding { get; private set; }

    /// <summary>
    /// Gets the stage lifecycle status.
    /// </summary>
    public StageStatus Status { get; private set; }

    /// <summary>
    /// Gets how Championship / Groups matches are generated for this stage.
    /// </summary>
    /// <remarks>Cup and Swiss materialization ignore this value. Default is <see cref="MatchGenerationFormat.SingleRoundRobin"/>.</remarks>
    public MatchGenerationFormat MatchGenerationFormat { get; private set; }

    /// <summary>
    /// Gets Swiss Kind settings when this stage is Swiss; otherwise <see langword="null"/>.
    /// </summary>
    public SwissSettings? SwissSettings { get; private set; }

    /// <summary>
    /// Gets the persisted multi-round cup tree definition when this cup phase was born as a tree; otherwise <see langword="null"/>.
    /// </summary>
    public CupShape? CupShape { get; private set; }

    /// <summary>
    /// Gets a value indicating whether this cup phase carries a persisted multi-round tree shape.
    /// </summary>
    public bool HasCupShape => CupShape is not null;

    /// <summary>
    /// Gets the shared group capacity when every group has the same <see cref="Group.Capacity"/>;
    /// otherwise <see langword="null"/> (no groups, or heterogeneous capacities).
    /// </summary>
    public int? UniformGroupCapacity
    {
        get
        {
            if (_groups.Count == 0)
            {
                return null;
            }

            var first = _groups[0].Capacity;
            return _groups.TrueForAll(group => group.Capacity == first) ? first : null;
        }
    }

    /// <summary>
    /// Gets Places N for a Groups stage: the sum of each group's <see cref="Group.Capacity"/>.
    /// </summary>
    public int TotalGroupCapacity => _groups.Sum(group => group.Capacity);

    /// <summary>
    /// Gets a value indicating whether this stage is configured as Swiss Kind.
    /// </summary>
    public bool IsSwiss => SwissSettings is not null;

    /// <summary>
    /// Gets the groups in this stage.
    /// </summary>
    public IReadOnlyList<Group> Groups => _groups.AsReadOnly();

    /// <summary>
    /// Gets the rounds in this stage.
    /// </summary>
    public IReadOnlyList<Round> Rounds => _rounds.AsReadOnly();

    /// <summary>
    /// Gets the matchdays in this stage.
    /// </summary>
    public IReadOnlyList<Matchday> Matchdays => _matchdays.AsReadOnly();

    /// <summary>
    /// Gets the positional slots in this stage.
    /// </summary>
    public IReadOnlyList<Slot> Slots => _slots.AsReadOnly();

    /// <summary>
    /// Gets the structural Cup confrontation potentials (distinct from materialized fixtures).
    /// </summary>
    public IReadOnlyList<BracketPair> BracketPairs => _bracketPairs.AsReadOnly();

    /// <summary>
    /// Gets the direct slot assignments (configuration feeds).
    /// </summary>
    public IReadOnlyList<DirectAssignment> DirectAssignments => _directAssignments.AsReadOnly();

    /// <summary>
    /// Gets the Affectation authoring set (manual population producers). Not runtime membership.
    /// </summary>
    public IReadOnlyList<CompositionEntry> AffectationAuthoring => _affectationAuthoring.AsReadOnly();

    /// <summary>
    /// Gets the runtime population membership (Draw / Live pool). Union of Affectation authoring and Apply resolutions.
    /// </summary>
    public IReadOnlyList<CompositionEntry> CompositionEntries => _compositionEntries.AsReadOnly();

    /// <summary>
    /// Gets ForForm Apply provenances (path fingerprint → entry). Execution detail for Structure reads.
    /// </summary>
    public IReadOnlyList<FormPathResolution> FormPathResolutions => _formPathResolutions.AsReadOnly();

    /// <summary>
    /// Gets Qual/Prog Apply provenances for group memberships.
    /// </summary>
    public IReadOnlyList<GroupResolutionProvenance> GroupResolutionProvenances =>
        _groupResolutionProvenances.AsReadOnly();

    /// <summary>
    /// Gets the draws owned by this stage.
    /// </summary>
    public IReadOnlyList<Draw> Draws => _draws.AsReadOnly();

    /// <summary>
    /// Gets the standing penalties owned by this stage.
    /// Applicable solely by presence in this collection (no Active/Revoked status).
    /// </summary>
    public IReadOnlyList<Penalty> Penalties => _penalties.AsReadOnly();

    /// <summary>
    /// Gets materialized calendar placements (one per attached <see cref="MatchId"/>).
    /// </summary>
    public IReadOnlyList<MatchPlacement> MatchPlacements => _matchPlacements.AsReadOnly();

    /// <summary>
    /// Gets recorded Swiss byes (pairing events — no Fixture/Match).
    /// </summary>
    public IReadOnlyList<SwissBye> SwissByeHistory => _swissByeHistory.AsReadOnly();

    private bool HasStructure => _groups.Count > 0 || _rounds.Count > 0 || _matchdays.Count > 0;

    /// <summary>
    /// Creates a new stage in Draft status with a regulation materialized from the competition.
    /// </summary>
    /// <param name="competitionId">The owning competition identity.</param>
    /// <param name="name">The stage name.</param>
    /// <param name="competitionRegulation">The competition regulation to materialize from.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created stage.</returns>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        Regulation competitionRegulation,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        const bool classifying = true;
        return Create(
            competitionId,
            name,
            StageRegulation.MaterializeFrom(competitionRegulation),
            DefaultsBinding.AllBound(classifying),
            clock);
    }

    /// <summary>
    /// Creates a new stage in Draft status with a generated identity, materializing regulation from the competition.
    /// </summary>
    /// <param name="competitionId">The owning competition identity.</param>
    /// <param name="name">The stage name.</param>
    /// <param name="competitionRegulation">The competition regulation to materialize from.</param>
    /// <param name="id">The stage identity (must not be empty).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created stage.</returns>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        Regulation competitionRegulation,
        StageId id,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        const bool classifying = true;
        return Create(
            competitionId,
            name,
            StageRegulation.MaterializeFrom(competitionRegulation),
            DefaultsBinding.AllBound(classifying),
            id,
            clock);
    }

    /// <summary>
    /// Creates a new stage in Draft status with an independent copy of the given stage regulation.
    /// Binding defaults to all-bound for classifying capacity when standing is present.
    /// </summary>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        IClock clock) =>
        Create(
            competitionId,
            name,
            regulation,
            DefaultsBinding.AllBound(regulation.StandingRules is not null),
            StageId.New(),
            clock);

    /// <summary>
    /// Creates a new stage with an explicit defaults binding (MaterializeFrom + AllBound path).
    /// </summary>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        DefaultsBinding defaultsBinding,
        IClock clock) =>
        Create(competitionId, name, regulation, defaultsBinding, StageId.New(), clock);

    /// <summary>
    /// Creates a new stage in Draft status with an explicit identity and an independent copy of the given stage regulation.
    /// </summary>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        StageId id,
        IClock clock) =>
        Create(
            competitionId,
            name,
            regulation,
            DefaultsBinding.AllBound(regulation.StandingRules is not null),
            id,
            clock);

    /// <summary>
    /// Creates a new stage in Draft with explicit regulation and defaults binding.
    /// </summary>
    public static Stage Create(
        CompetitionId competitionId,
        StageName name,
        StageRegulation regulation,
        DefaultsBinding defaultsBinding,
        StageId id,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(regulation);
        ArgumentNullException.ThrowIfNull(defaultsBinding);
        ArgumentNullException.ThrowIfNull(clock);

        var stage = new Stage(id, competitionId, name, regulation.Copy(), defaultsBinding.Copy());
        stage.Raise(new StageCreated(stage.Id, competitionId, name.Value, clock));
        return stage;
    }

    /// <summary>
    /// Resolves the effective TieFormat for a round using living inheritance.
    /// </summary>
    public static TieFormat ResolveEffectiveTieFormat(Round round, StageRegulation regulation) =>
        TieFormat.ResolveEffective(round.TieFormat, regulation.TieFormat);

    /// <summary>
    /// Resolves the effective TieFormat when no round is available (stage default, else <see cref="TieFormat.DefaultOneLeg"/>).
    /// </summary>
    public static TieFormat ResolveEffectiveDefault(StageRegulation regulation) =>
        TieFormat.ResolveEffective(null, regulation.TieFormat);

    /// <summary>
    /// Rebuilds inbound progression source registrations from peer <see cref="StageRegulation.ProgressionRules"/>.
    /// Call after loading competition stages from persistence (the registry is not stored).
    /// </summary>
    /// <param name="competitionStages">Stages whose rules participate in cross-phase registration.</param>
    internal static void SyncInboundProgressionRegistries(IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);

        foreach (var destination in competitionStages)
        {
            destination._inboundProgressionSourceStageIds.Clear();
        }

        foreach (var source in competitionStages)
        {
            if (source.Regulation.ProgressionRules is not { } rules)
            {
                continue;
            }

            foreach (var path in rules.Paths)
            {
                if (path.Destination.SlotKey is null)
                {
                    continue;
                }

                var destination = competitionStages.FirstOrDefault(stage => stage.Id.Equals(path.Destination.StageId));
                destination?.RegisterInboundProgressionSource(source.Id, path.Destination.SlotKey);
            }
        }
    }

    /// <summary>
    /// Replaces the stage regulation as a whole (specialization). Unbinds heritable parts that change.
    /// Allowed in Draft only (structure locked from Ready).
    /// </summary>
    public void ReplaceRegulation(StageRegulation regulation, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(regulation);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        UnbindChangedMatchParts(Regulation.MatchRules, regulation.MatchRules);
        UnbindChangedStandingParts(Regulation.StandingRules, regulation.StandingRules);

        Regulation = regulation.Copy();
        EnsureStandingRulesInvariant();
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces match rules (specialization). Unbinds each Match part whose value changes.
    /// Allowed in Draft only (structure locked from Ready).
    /// </summary>
    public void ReplaceMatchRules(MatchRules matchRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(matchRules);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        UnbindChangedMatchParts(Regulation.MatchRules, matchRules);
        Regulation = Regulation.WithMatchRules(matchRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces standing rules only. Allowed after Start (calculation ≠ structure).
    /// Specialization: unbinds Points and RankingCriteria.
    /// </summary>
    public void ReplaceStandingRules(StandingRules standingRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(standingRules);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStandingRulesMutable();

        if (Regulation.StandingRules is null || StageClassification.IsNonClassifyingPhase(this))
        {
            throw new DomainException(
                "Standing rules cannot be replaced on a non-classifying stage (StandingRules absent).",
                StageErrorCodes.StandingRulesInvariant);
        }

        DefaultsBinding = DefaultsBinding
            .Unbind(HeritableRegulationPart.Points)
            .Unbind(HeritableRegulationPart.RankingCriteria);

        Regulation = Regulation.WithStandingRules(standingRules);
        Raise(new StageStandingRulesReplaced(Id, clock));
    }

    /// <summary>
    /// Copies bound heritable parts from Competition defaults into this stage's effective regulation.
    /// Never mutates <see cref="DefaultsBinding"/>. No-op when status is not Draft or Ready.
    /// </summary>
    public void PropagateBoundDefaults(Regulation competitionRegulation, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        ArgumentNullException.ThrowIfNull(clock);

        if (Status is not StageStatus.Draft)
        {
            return;
        }

        var match = Regulation.MatchRules;
        var duration = DefaultsBinding.IsBound(HeritableRegulationPart.MatchDuration)
            ? CloneMatchDuration(competitionRegulation.MatchRules.Duration)
            : match.Duration;
        var administrative = DefaultsBinding.IsBound(HeritableRegulationPart.AdministrativeResult)
            ? CloneAdministrative(competitionRegulation.MatchRules.AdministrativeResultPolicy)
            : match.AdministrativeResultPolicy;
        var extraTime = DefaultsBinding.IsBound(HeritableRegulationPart.ExtraTime)
            ? CloneExtraTime(competitionRegulation.MatchRules.ExtraTimePolicy)
            : match.ExtraTimePolicy;
        var shootout = DefaultsBinding.IsBound(HeritableRegulationPart.PenaltyShootout)
            ? CloneShootout(competitionRegulation.MatchRules.PenaltyShootoutPolicy)
            : match.PenaltyShootoutPolicy;

        var nextMatch = new MatchRules(duration, administrative, extraTime, shootout);
        var nextStanding = Regulation.StandingRules;

        if (nextStanding is not null)
        {
            var points = DefaultsBinding.IsBound(HeritableRegulationPart.Points)
                ? ClonePoints(competitionRegulation.StandingRules.Points)
                : nextStanding.Points;
            var criteria = DefaultsBinding.IsBound(HeritableRegulationPart.RankingCriteria)
                ? competitionRegulation.StandingRules.RankingCriteria
                : nextStanding.RankingCriteria;
            nextStanding = new StandingRules(points, criteria);
        }

        var previous = Regulation;
        Regulation = previous.WithMatchRules(nextMatch);
        if (nextStanding is not null)
        {
            Regulation = Regulation.WithStandingRules(nextStanding);
        }

        if (!Regulation.Equals(previous))
        {
            Raise(new StageRegulationReplaced(Id, clock));
        }
    }

    /// <summary>
    /// Rebinds a heritable part to Competition defaults (copies value + marks bound).
    /// Domain primitive — no Host/SPA surface.
    /// </summary>
    public void BindToCompetition(HeritableRegulationPart part, Regulation competitionRegulation, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionRegulation);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        switch (part)
        {
            case HeritableRegulationPart.MatchDuration:
                Regulation = Regulation.WithMatchRules(
                    new MatchRules(
                        CloneMatchDuration(competitionRegulation.MatchRules.Duration),
                        Regulation.MatchRules.AdministrativeResultPolicy,
                        Regulation.MatchRules.ExtraTimePolicy,
                        Regulation.MatchRules.PenaltyShootoutPolicy));
                break;
            case HeritableRegulationPart.ExtraTime:
                Regulation = Regulation.WithMatchRules(
                    new MatchRules(
                        Regulation.MatchRules.Duration,
                        Regulation.MatchRules.AdministrativeResultPolicy,
                        CloneExtraTime(competitionRegulation.MatchRules.ExtraTimePolicy),
                        Regulation.MatchRules.PenaltyShootoutPolicy));
                break;
            case HeritableRegulationPart.PenaltyShootout:
                Regulation = Regulation.WithMatchRules(
                    new MatchRules(
                        Regulation.MatchRules.Duration,
                        Regulation.MatchRules.AdministrativeResultPolicy,
                        Regulation.MatchRules.ExtraTimePolicy,
                        CloneShootout(competitionRegulation.MatchRules.PenaltyShootoutPolicy)));
                break;
            case HeritableRegulationPart.AdministrativeResult:
                Regulation = Regulation.WithMatchRules(
                    new MatchRules(
                        Regulation.MatchRules.Duration,
                        CloneAdministrative(competitionRegulation.MatchRules.AdministrativeResultPolicy),
                        Regulation.MatchRules.ExtraTimePolicy,
                        Regulation.MatchRules.PenaltyShootoutPolicy));
                break;
            case HeritableRegulationPart.Points:
                EnsureStandingPresentForBind();
                Regulation = Regulation.WithStandingRules(
                    new StandingRules(
                        ClonePoints(competitionRegulation.StandingRules.Points),
                        [.. Regulation.StandingRules!.RankingCriteria]));
                break;
            case HeritableRegulationPart.RankingCriteria:
                EnsureStandingPresentForBind();
                Regulation = Regulation.WithStandingRules(
                    new StandingRules(
                        Regulation.StandingRules!.Points,
                        [.. competitionRegulation.StandingRules.RankingCriteria]));
                break;
            default:
                throw new DomainException(
                    $"Unknown heritable regulation part '{part}'.",
                    StageErrorCodes.InvalidTransition);
        }

        DefaultsBinding = DefaultsBinding.Bind(part);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Clears standing rules (Cup/KO alignment). Draft only.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void ClearStandingRules(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        if (Regulation.StandingRules is null)
        {
            return;
        }

        Regulation = Regulation.WithStandingRules(null);
        EnsureStandingRulesInvariant();
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Seeds standing rules from competition defaults when absent (classifying phases).
    /// Allowed in Draft only (structure locked from Ready). No-op when standing already present.
    /// </summary>
    /// <param name="standingDefaults">Competition standing defaults .</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void SeedStandingRules(StandingRules standingDefaults, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(standingDefaults);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        if (Regulation.StandingRules is not null)
        {
            return;
        }

        Regulation = Regulation.WithStandingRules(standingDefaults);
        EnsureStandingRulesInvariant();
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces the stage default tie format. Rounds without an override inherit this value live;
    /// it is not copied when a round is added. Draft always when structure is mutable; Ready only
    /// when there is no effective change (see <see cref="EnsureTieFormatMutationAllowed"/>).
    /// The Application layer refuses Ready stages with attached matches via
    /// <c>Application.TieFormatFrozenByMatches</c>.
    /// </summary>
    /// <param name="tieFormat">The new default tie format, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceDefaultTieFormat(TieFormat? tieFormat, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureTieFormatMutationAllowed(
            replaceDefault: true,
            defaultTieFormat: tieFormat,
            roundEdits: EmptyRoundTieEdits);
        Regulation = Regulation.WithTieFormat(tieFormat);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Ensures a combined TieFormat edit is allowed: Draft always (structure mutable);
    /// Ready only when every effective default and round format stays unchanged; otherwise StructureLocked.
    /// </summary>
    public void EnsureTieFormatMutationAllowed(
        bool replaceDefault,
        TieFormat? defaultTieFormat,
        IReadOnlyDictionary<RoundId, TieFormat?> roundEdits)
    {
        ArgumentNullException.ThrowIfNull(roundEdits);

        if (Status is StageStatus.Draft)
        {
            EnsureStructureMutable();
            return;
        }

        if (Status is StageStatus.Ready)
        {
            if (AllEffectiveTieFormatsUnchanged(replaceDefault, defaultTieFormat, roundEdits))
            {
                return;
            }

            throw new DomainException(
                $"Structure cannot be modified when status is '{Status}'.",
                StageErrorCodes.StructureLocked);
        }

        EnsureStructureMutable();
    }

    /// <summary>
    /// Gets a draw by identity.
    /// </summary>
    /// <param name="drawId">The draw identity.</param>
    /// <returns>The draw.</returns>
    public Draw GetDraw(DrawId drawId) =>
        _draws.FirstOrDefault(d => d.Id.Equals(drawId))
        ?? throw new DomainException($"Draw '{drawId}' was not found.", StageErrorCodes.DrawNotFound);

    /// <summary>
    /// Finds a draw by identity, if any.
    /// </summary>
    public Draw? FindDraw(DrawId drawId) =>
        _draws.FirstOrDefault(d => d.Id.Equals(drawId));

    /// <summary>
    /// Determines whether a round is present.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <returns><see langword="true"/> if present; otherwise, <see langword="false"/>.</returns>
    public bool HasRound(RoundId roundId) => _rounds.Any(r => r.Id.Equals(roundId));

    /// <summary>
    /// Determines whether a matchday is present.
    /// </summary>
    /// <param name="matchdayId">The matchday identity.</param>
    /// <returns><see langword="true"/> if present; otherwise, <see langword="false"/>.</returns>
    public bool HasMatchday(MatchdayId matchdayId) => _matchdays.Any(m => m.Id.Equals(matchdayId));

    /// <summary>
    /// Gets a fixture by identity.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <returns>The fixture.</returns>
    public Fixture GetFixture(FixtureId fixtureId) =>
        FindFixture(fixtureId)
        ?? throw new DomainException($"Fixture '{fixtureId}' was not found.", StageErrorCodes.FixtureNotFound);

    /// <summary>
    /// Finds a fixture by identity, if any.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <returns>The fixture, or <see langword="null"/>.</returns>
    public Fixture? FindFixture(FixtureId fixtureId) =>
        _rounds.Select(r => r.FindFixture(fixtureId)).FirstOrDefault(f => f is not null)
        ?? _matchdays.Select(m => m.FindFixture(fixtureId)).FirstOrDefault(f => f is not null);

    /// <summary>
    /// Finds a fixture bound to the given structural <see cref="BracketPair"/> key, if any.
    /// </summary>
    /// <param name="pairKey">The persistent pair key (e.g. P1).</param>
    /// <returns>The fixture, or <see langword="null"/>.</returns>
    public Fixture? FindFixtureByBracketPairKey(string pairKey)
    {
        var key = BracketPair.NormalizePairKey(pairKey);
        return EnumerateFixtures()
            .FirstOrDefault(fixture =>
                fixture.BracketPairKey is not null
                && string.Equals(fixture.BracketPairKey, key, StringComparison.Ordinal));
    }

    /// <summary>
    /// Finds the fixture that currently attaches <paramref name="matchId"/>, if any.
    /// </summary>
    /// <param name="matchId">The match identity.</param>
    /// <returns>The fixture identity, or <see langword="null"/>.</returns>
    public FixtureId? FindFixtureIdContainingMatch(MatchId matchId)
    {
        foreach (var fixture in EnumerateFixtures())
        {
            if (fixture.Contains(matchId))
            {
                return fixture.Id;
            }
        }

        return null;
    }

    /// <summary>
    /// Determines whether a fixture is present.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <returns><see langword="true"/> if present; otherwise, <see langword="false"/>.</returns>
    public bool HasFixture(FixtureId fixtureId) => FindFixture(fixtureId) is not null;

    /// <summary>
    /// Determines whether a match identity is attached to any fixture in this stage.
    /// </summary>
    /// <param name="matchId">The match identity.</param>
    /// <returns><see langword="true"/> if attached; otherwise, <see langword="false"/>.</returns>
    public bool HasMatch(MatchId matchId) =>
        _rounds.SelectMany(r => r.Fixtures).Any(f => f.Contains(matchId))
        || _matchdays.SelectMany(m => m.Fixtures).Any(f => f.Contains(matchId));

    /// <summary>
    /// Whether the display name may be renamed (not when the phase is completed).
    /// </summary>
    public bool CanRenameDisplayName() => Status is not StageStatus.Completed;

    /// <summary>
    /// Renames the stage. No-op when the normalized name is unchanged.
    /// </summary>
    /// <param name="name">The new name.</param>
    public void Rename(StageName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        EnsureDisplayNameMutable();

        if (Name.Equals(name))
        {
            return;
        }

        Name = name;
    }

    /// <summary>
    /// Sets how RR (matchday-based) matches are generated. No-op when unchanged.
    /// </summary>
    /// <remarks>
    /// Topology gate (not product format names): forbidden when Swiss or when knockout rounds exist.
    /// Allowed for unstructured Draft, Championship (matchdays), and Groups (+ matchdays).
    /// </remarks>
    /// <param name="format">The match generation format.</param>
    public void SetMatchGenerationFormat(MatchGenerationFormat format)
    {
        EnsureStructureMutable();

        if (MatchGenerationFormat == format)
        {
            return;
        }

        if (!Enum.IsDefined(format))
        {
            throw new DomainException(
                $"Unknown match generation format '{format}'.",
                StageErrorCodes.InvalidMatchGenerationFormat);
        }

        EnsureMatchGenerationFormatApplicable();
        MatchGenerationFormat = format;
    }

    private static readonly IReadOnlyDictionary<RoundId, TieFormat?> EmptyRoundTieEdits =
        new Dictionary<RoundId, TieFormat?>();

    /// <summary>
    /// Prepares the stage for its current abstraction level (Draft to Ready).
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Prepare(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus(StageStatus.Draft, "Stage can only be prepared from Draft.");

        if (!HasStructure && !IsSwiss)
        {
            throw new DomainException(
                "Stage requires structure before Prepare.",
                StageErrorCodes.NotReady);
        }

        if (IsSwiss && SwissSettings is null)
        {
            throw new DomainException(
                "Swiss stage requires SwissSettings before Prepare.",
                StageErrorCodes.NotReady);
        }

        // Elimination: ≥1 Round is enough; fixtures optional for Prepare.
        // Championship: Matchdays only. Groups format: Groups + Matchdays + ≥1 entry.
        // Swiss: SwissSettings is enough — Matchdays are created by GenerateNextRound.
        if (_rounds.Count == 0 && _groups.Count > 0)
        {
            if (_matchdays.Count == 0)
            {
                throw new DomainException(
                    "Poule stage requires at least one matchday before Prepare.",
                    StageErrorCodes.InvalidConfiguration);
            }
        }

        EnsureLocalSlotConfigurationForPrepare();

        Status = StageStatus.Ready;
        Raise(new StagePrepared(Id, clock));
    }

    /// <summary>
    /// Starts the stage (Ready to Running).
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">Participant snapshots for matches attached to this stage.</param>
    public void Start(IClock clock, IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(materializedParticipants);
        EnsureStatus(StageStatus.Ready, "Stage can only be started from Ready.");
        CupEntryRoundStartGate.EnsureEntryRoundReady(this, materializedParticipants);
        EnsureInitialRoundPlayableWhenPositional();
        Status = StageStatus.Running;
        Raise(new StageStarted(Id, clock));
    }

    /// <summary>
    /// Suspends a running stage.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Suspend(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus(StageStatus.Running, "Stage can only be suspended from Running.");
        Status = StageStatus.Suspended;
        Raise(new StageSuspended(Id, clock));
    }

    /// <summary>
    /// Resumes a suspended stage.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Resume(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus(StageStatus.Suspended, "Stage can only be resumed from Suspended.");
        Status = StageStatus.Running;
        Raise(new StageResumed(Id, clock));
    }

    /// <summary>
    /// Completes the stage.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void Complete(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (Status is not (StageStatus.Running or StageStatus.Suspended))
        {
            throw new DomainException(
                $"Stage cannot be completed from '{Status}'.",
                StageErrorCodes.InvalidTransition);
        }

        Status = StageStatus.Completed;
        Raise(new StageCompleted(Id, clock));
    }

    /// <summary>
    /// Reverts the stage from Ready to Draft (structure authoring).
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void RevertToDraft(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus(StageStatus.Ready, "Stage can only revert to Draft from Ready.");
        Status = StageStatus.Draft;
        Raise(new StageRevertedToDraft(Id, clock));
    }

    /// <summary>
    /// Reverts the stage from Running or Suspended to Ready (pause exploitation).
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    public void RevertToReady(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (Status is not (StageStatus.Running or StageStatus.Suspended))
        {
            throw new DomainException(
                $"Stage cannot revert to Ready from '{Status}'.",
                StageErrorCodes.InvalidTransition);
        }

        Status = StageStatus.Ready;
        Raise(new StageRevertedToReady(Id, clock));
    }

    private static void EnsurePermutation<TId>(IReadOnlyList<TId> ordered, IReadOnlyList<TId> current)
        where TId : notnull
    {
        if (ordered.Count != current.Count
            || ordered.Distinct().Count() != ordered.Count
            || ordered.Any(id => !current.Contains(id)))
        {
            throw new DomainException(
                "Order must be a permutation of the current identities.",
                StageErrorCodes.InvalidOrder);
        }
    }

    private static MatchDuration CloneMatchDuration(MatchDuration source) =>
        new(source.DurationPerPeriod, source.NumberOfPeriods, source.HalfTimeDuration);

    private static AdministrativeResultPolicy CloneAdministrative(AdministrativeResultPolicy source) =>
        new(source.ForfeitWinnerGoals, source.ForfeitLoserGoals);

    private static ExtraTimePolicy? CloneExtraTime(ExtraTimePolicy? source) =>
        source is null ? null : new ExtraTimePolicy(source.DurationPerPeriod, source.NumberOfPeriods);

    private static PenaltyShootoutPolicy? CloneShootout(PenaltyShootoutPolicy? source) =>
        source is null ? null : new PenaltyShootoutPolicy(source.InitialKicksPerTeam);

    private static PointsPolicy ClonePoints(PointsPolicy source) =>
        new(source.WinPoints, source.DrawPoints, source.LossPoints);

    private void UnbindChangedMatchParts(MatchRules before, MatchRules after)
    {
        if (!before.Duration.Equals(after.Duration))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.MatchDuration);
        }

        if (!Equals(before.ExtraTimePolicy, after.ExtraTimePolicy))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.ExtraTime);
        }

        if (!Equals(before.PenaltyShootoutPolicy, after.PenaltyShootoutPolicy))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.PenaltyShootout);
        }

        if (!before.AdministrativeResultPolicy.Equals(after.AdministrativeResultPolicy))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.AdministrativeResult);
        }
    }

    private void UnbindChangedStandingParts(StandingRules? before, StandingRules? after)
    {
        if (before is null && after is null)
        {
            return;
        }

        if (before is null || after is null)
        {
            DefaultsBinding = DefaultsBinding
                .Unbind(HeritableRegulationPart.Points)
                .Unbind(HeritableRegulationPart.RankingCriteria);
            return;
        }

        if (!before.Points.Equals(after.Points))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.Points);
        }

        if (!before.RankingCriteria.SequenceEqual(after.RankingCriteria))
        {
            DefaultsBinding = DefaultsBinding.Unbind(HeritableRegulationPart.RankingCriteria);
        }
    }

    private void EnsureStandingPresentForBind()
    {
        if (Regulation.StandingRules is null)
        {
            throw new DomainException(
                "Standing rules cannot be bound on a stage without StandingRules.",
                StageErrorCodes.StandingRulesInvariant);
        }
    }

    private void EnsureStandingRulesMutable()
    {
        switch (Status)
        {
            case StageStatus.Ready:
                throw new DomainException(
                    "Standing rules cannot be replaced while the stage is ready.",
                    StageErrorCodes.StandingRulesLocked);
            case StageStatus.Completed:
                throw new DomainException(
                    $"Standing rules cannot be modified when status is '{Status}'.",
                    StageErrorCodes.InvalidTransition);
        }
    }

    /// <summary>
    /// Enforces standing presence against current topology: classifying ⇒ Standing present; knockout ⇒ Standing absent.
    /// Unstructured stages impose no presence constraint (seed may exist before ConfigureStructure).
    /// </summary>
    private void EnsureStandingRulesInvariant()
    {
        if (StageClassification.IsClassifyingPhase(this) && Regulation.StandingRules is null)
        {
            throw new DomainException(
                "A classifying stage must have StandingRules.",
                StageErrorCodes.StandingRulesInvariant);
        }

        if (StageClassification.IsNonClassifyingPhase(this) && Regulation.StandingRules is not null)
        {
            throw new DomainException(
                "A non-classifying (knockout) stage must not have StandingRules.",
                StageErrorCodes.StandingRulesInvariant);
        }
    }

    private void EnsureResolutionMutable()
    {
        if (Status is StageStatus.Completed)
        {
            throw new DomainException(
                $"Slot occupant cannot be resolved when status is '{Status}'.",
                StageErrorCodes.InvalidTransition);
        }
    }

    private void EnsureDisplayNameMutable()
    {
        if (!CanRenameDisplayName())
        {
            throw new DomainException(
                $"Display name cannot be renamed when status is '{Status}'.",
                StageErrorCodes.DisplayNameLocked);
        }
    }

    private void EnsureStructureMutable()
    {
        if (Status is not StageStatus.Draft)
        {
            throw new DomainException(
                $"Structure cannot be modified when status is '{Status}'.",
                StageErrorCodes.StructureLocked);
        }
    }

    private string? FindOperationalExitRulesRefusal() =>
        Status is not (StageStatus.Draft or StageStatus.Ready)
            ? StageErrorCodes.StructureLocked
            : null;

    private void EnsureOperationalExitRulesMutable()
    {
        if (FindOperationalExitRulesRefusal() is not null)
        {
            throw new DomainException(
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
                StageErrorCodes.StructureLocked);
        }
    }

    private bool StageHasAttachedMatch() =>
        _matchdays.SelectMany(matchday => matchday.Fixtures).Any(fixture => fixture.Attachments.Count > 0)
        || _rounds.SelectMany(round => round.Fixtures).Any(fixture => fixture.Attachments.Count > 0);

    /// <summary>
    /// Refuses a manual move when the entry still occupies a group under qualification or progression.
    /// Stale provenance left after a draw removal does not lock the next assignment.
    /// </summary>
    private void EnsureEntryGroupPlacementNotResolutionLocked(EntryId entryId)
    {
        if (HasQualificationOrProgressionGroupPlacement(entryId))
        {
            throw new DomainException(
                $"Entry '{entryId}' group membership is sealed by qualification/progression resolution.",
                StageErrorCodes.GroupPlacementResolutionLocked);
        }
    }

    private void EnsureCompositionWithdrawalAllowed(
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        if (_groups.All(group => !group.Contains(entryId)))
        {
            return;
        }

        if (HasQualificationOrProgressionGroupPlacement(entryId))
        {
            throw new DomainException(
                $"Cannot withdraw entry '{entryId}' from the composition: it is on a produced match, or its group placement comes from qualification or progression.",
                StageErrorCodes.CompositionWithdrawalGroupMembershipBlocked);
        }

        try
        {
            MaterializedOpponentCoherence.EnsureEntryNotBoundToAttachedMatch(
                this,
                entryId,
                materializedParticipants);
        }
        catch (DomainException exception) when (exception.Code == StageErrorCodes.MaterializedOpponentConflict)
        {
            throw new DomainException(
                $"Cannot withdraw entry '{entryId}' from the composition: it is on a produced match, or its group placement comes from qualification or progression.",
                StageErrorCodes.CompositionWithdrawalGroupMembershipBlocked);
        }
    }

    private void ClearMembershipOnWithdrawal(
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        EnsureCompositionWithdrawalAllowed(entryId, materializedParticipants);
        var owningGroup = _groups.FirstOrDefault(group => group.Contains(entryId));
        if (owningGroup is null)
        {
            return;
        }

        owningGroup.Remove(entryId);
        RemoveGroupResolutionProvenanceIfPresent(owningGroup.Id, entryId);
    }

    private bool HasQualificationOrProgressionGroupPlacement(EntryId entryId) =>
        _groupResolutionProvenances.Any(row =>
            row.EntryId.Equals(entryId)
            && (row.ProvenanceKind is ResolutionProvenanceKind.Qualification
                or ResolutionProvenanceKind.Progression)
            && _groups.Any(group => group.Id.Equals(row.GroupId) && group.Contains(entryId)));

    private void RemoveGroupResolutionProvenanceIfPresent(GroupId groupId, EntryId entryId) =>
        _groupResolutionProvenances.RemoveAll(row =>
            row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));

    /// <summary>
    /// Removes group membership without qualification/draw placement guards (hard membership shrink only).
    /// </summary>
    private void RemoveGroupMembershipIgnoringResolutionGuards(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var group = GetGroup(groupId);
        if (!group.Contains(entryId))
        {
            return;
        }

        MaterializedOpponentCoherence.EnsureEntryNotBoundToAttachedMatch(
            this,
            entryId,
            materializedParticipants);
        group.Remove(entryId);
        RemoveGroupResolutionProvenanceIfPresent(groupId, entryId);
    }

    /// <summary>
    /// Adds fixtures/matchdays and attaches matches during materialization.
    /// Registered cup trees may add while <see cref="StageStatus.Running"/>; removals stay Ready/Draft only.
    /// </summary>
    private void EnsureMatchProductionAddAllowed()
    {
        if (Status is StageStatus.Draft or StageStatus.Ready)
        {
            return;
        }

        if (CupShape is not null && Status is StageStatus.Running)
        {
            return;
        }

        throw new DomainException(
            $"Match production cannot be modified when status is '{Status}'.",
            StageErrorCodes.StructureLocked);
    }

    private void EnsureMatchProductionRemoveAllowed()
    {
        if (Status is StageStatus.Draft or StageStatus.Ready)
        {
            return;
        }

        throw new DomainException(
            $"Match production cannot be modified when status is '{Status}'.",
            StageErrorCodes.StructureLocked);
    }

    private void EnsureCanAddRound()
    {
        if (CupShape is not null)
        {
            throw new DomainException(
                "Manual round addition is not allowed on a multi-round cup tree.",
                StageErrorCodes.CupTreeRoundAdditionForbidden);
        }

        EnsureNotSwiss("Rounds");
        if (_groups.Count > 0)
        {
            throw new DomainException(
                "Rounds cannot be combined with groups.",
                StageErrorCodes.InvalidComposition);
        }

        if (_matchdays.Count > 0)
        {
            throw new DomainException(
                "Rounds cannot be combined with matchdays.",
                StageErrorCodes.InvalidComposition);
        }
    }

    private void EnsureCanAddMatchday()
    {
        if (_rounds.Count > 0)
        {
            throw new DomainException(
                "Matchdays cannot be combined with rounds.",
                StageErrorCodes.InvalidComposition);
        }
    }

    /// <summary>
    /// MatchGenerationFormat applies only to RR topology (no Swiss, no knockout rounds).
    /// </summary>
    private void EnsureMatchGenerationFormatApplicable()
    {
        if (IsSwiss)
        {
            throw new DomainException(
                "Match generation format cannot be set when Swiss settings are present.",
                StageErrorCodes.MatchGenerationFormatNotApplicable);
        }

        if (_rounds.Count > 0)
        {
            throw new DomainException(
                "Match generation format cannot be set when knockout rounds are present.",
                StageErrorCodes.MatchGenerationFormatNotApplicable);
        }
    }

    private void EnsureStatus(StageStatus expected, string message)
    {
        if (Status != expected)
        {
            throw new DomainException(message, StageErrorCodes.InvalidTransition);
        }
    }

    private bool IsSlotFedByLocalProgression(string slotKey) =>
        Regulation.ProgressionRules?.Paths.Any(p =>
            p.Destination.StageId.Equals(Id)
            && string.Equals(p.Destination.SlotKey, slotKey, StringComparison.Ordinal))
        == true;

    private bool IsSlotReferencedByLocalProgression(string slotKey) =>
        IsSlotFedByLocalProgression(slotKey);

    private bool IsSlotFedByInboundProgression(string slotKey, IReadOnlyList<Stage> competitionStages) =>
        IsSlotReferencedByInboundProgression(slotKey, competitionStages);

    private bool IsSlotFedByInboundQualification(string slotKey, IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        var key = Slot.NormalizeKey(slotKey);
        return competitionStages.Any(source =>
            !source.Id.Equals(Id)
            && source.Regulation.QualificationRules?.Paths.Any(path =>
                path.Destination.StageId.Equals(Id)
                && path.Destination.SlotKey is not null
                && string.Equals(Slot.NormalizeKey(path.Destination.SlotKey), key, StringComparison.Ordinal))
            == true);
    }

    private bool IsSlotReferencedByInboundProgression(
        string slotKey,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);

        return competitionStages.Any(source =>
            !source.Id.Equals(Id)
            && source.Regulation.ProgressionRules?.Paths.Any(path =>
                path.Destination.StageId.Equals(Id)
                && path.Destination.SlotKey is not null
                && string.Equals(path.Destination.SlotKey, slotKey, StringComparison.Ordinal))
            == true);
    }

    private bool IsSlotReferencedByFixture(string slotKey) =>
        EnumerateFixtures().Any(f =>
            string.Equals(f.SlotAKey, slotKey, StringComparison.Ordinal)
            || string.Equals(f.SlotBKey, slotKey, StringComparison.Ordinal));

    private IEnumerable<Fixture> EnumerateFixtures() =>
        _rounds.SelectMany(r => r.Fixtures).Concat(_matchdays.SelectMany(m => m.Fixtures));

    private void EnsureSlotKeysExist(string? slotAKey, string? slotBKey)
    {
        if (slotAKey is not null && FindSlot(slotAKey) is null)
        {
            throw new DomainException(
                $"Slot '{Slot.NormalizeKey(slotAKey)}' was not found.",
                StageErrorCodes.SlotNotFound);
        }

        if (slotBKey is not null && FindSlot(slotBKey) is null)
        {
            throw new DomainException(
                $"Slot '{Slot.NormalizeKey(slotBKey)}' was not found.",
                StageErrorCodes.SlotNotFound);
        }
    }

    private void EnsureStructuralConfrontationSource(
        string sourcePairKey,
        string errorCode = RulesErrorCodes.ProgressionRulesInvalid)
    {
        // Cup: structural identity is BracketPair.PairKey only (not FixtureId).
        if (FindBracketPair(sourcePairKey) is not null)
        {
            return;
        }

        // After materialize, a fixture may still expose the same PairKey.
        if (FindFixtureByBracketPairKey(sourcePairKey) is not null)
        {
            return;
        }

        throw new DomainException(
            $"Confrontation source '{sourcePairKey}' was not found on the stage form.",
            errorCode);
    }

    /// <summary>
    /// Winner Sorties must exit the championship-path terminal round (not an intermediate KO round).
    /// </summary>
    private void EnsureWinnerPathOnChampionshipTerminal(ProgressionPath path)
    {
        if (path.Outcome != ProgressionOutcome.Winner)
        {
            return;
        }

        if (CupShape is not null)
        {
            var pair = FindBracketPair(path.SourcePairKey);
            if (pair is not null && !pair.IsThirdPlace && pair.RoundNumber != CupShape.RoundCount)
            {
                throw new DomainException(
                    "Progression Winner path must use a source on the championship-path terminal round.",
                    RulesErrorCodes.ProgressionRulesInvalid);
            }

            return;
        }

        if (ProgressionChampionshipPath.TerminalRound(Rounds, CupShape, _bracketPairs) is null)
        {
            throw new DomainException(
                "Progression Winner path requires a championship-path terminal round.",
                RulesErrorCodes.ProgressionRulesInvalid);
        }

        var owningRound = FindRoundForProgressionSource(path.SourcePairKey);
        if (owningRound is not null
            && !ProgressionChampionshipPath.IsChampionshipTerminal(
                Rounds,
                owningRound.Id,
                CupShape,
                _bracketPairs))
        {
            throw new DomainException(
                "Progression Winner path must use a source on the championship-path terminal round.",
                RulesErrorCodes.ProgressionRulesInvalid);
        }
    }

    /// <summary>
    /// Resolves the round that owns a confrontation source PairKey (fixture bound to BracketPairKey,
    /// or entry-round when a structural BracketPair exists on a multi-round Cup).
    /// </summary>
    public Round? FindRoundForConfrontationKey(string sourcePairKey)
    {
        var byPairKey = _rounds.FirstOrDefault(r =>
            r.Fixtures.Any(f =>
                string.Equals(f.BracketPairKey, sourcePairKey, StringComparison.Ordinal)));
        if (byPairKey is not null)
        {
            return byPairKey;
        }

        var structural = FindBracketPair(sourcePairKey);
        if (structural is null || _rounds.Count == 0)
        {
            return null;
        }

        if (CupShape is not null)
        {
            return ResolveRoundForCupConfrontation(structural);
        }

        return _rounds[0];
    }

    /// <summary>
    /// Gets a value indicating whether this stage is a persisted multi-round cup tree.
    /// </summary>
    public bool IsMultiRoundCupTree => CupShape is { RoundCount: > 1 };

    /// <summary>
    /// Gets slot keys that accept draw, manual, or cross-phase placement (entry round only on multi-round trees).
    /// </summary>
    public IReadOnlyList<string> PlaceableSlotKeys
    {
        get
        {
            if (!IsMultiRoundCupTree)
            {
                return [.. Slots.Select(slot => slot.SlotKey)];
            }

            return Slots
                .Where(slot => IsCupEntryRoundSlot(slot.SlotKey))
                .Select(slot => slot.SlotKey)
                .ToArray();
        }
    }

    /// <summary>
    /// Gets the structural place count exposed for hubs and draw metrics (entry round on multi-round trees).
    /// </summary>
    public int PlaceableSlotCount => !IsMultiRoundCupTree ? Slots.Count : CupShape!.EntrySlotCount;

    /// <summary>
    /// Returns whether <paramref name="slotKey"/> can receive draw, manual, or cross-phase placement.
    /// </summary>
    public bool IsPlaceableSlot(string slotKey)
    {
        var key = Slot.NormalizeKey(slotKey);
        return FindSlot(key) is not null && (!IsMultiRoundCupTree || IsCupEntryRoundSlot(key));
    }

    /// <summary>
    /// Returns whether <paramref name="slotKey"/> belongs to the cup entry round (assignable / drawable).
    /// </summary>
    public bool IsCupEntryRoundSlot(string slotKey) =>
        CupShape is not null
        && CupShape.IsEntryRoundSlotKey(Slot.NormalizeKey(slotKey), CupShape.EntrySlotCount);

    /// <summary>
    /// Resolves the effective TieFormat for a confrontation key on this stage.
    /// </summary>
    public TieFormat ResolveEffectiveTieFormatForKey(string sourcePairKey)
    {
        var round = FindRoundForConfrontationKey(sourcePairKey);

        // Non-addressable confrontation keys fall back to living stage default (not round inheritance).
        return round is not null
            ? ResolveEffectiveTieFormat(round, Regulation)
            : TieFormat.ResolveEffective(null, Regulation.TieFormat);
    }

    /// <summary>
    /// Resolves the round that owns a path source PairKey (fixture bound to BracketPairKey,
    /// or entry round when a structural BracketPair exists).
    /// </summary>
    private Round? FindRoundForProgressionSource(string sourcePairKey) =>
        FindRoundForConfrontationKey(sourcePairKey);

    /// <summary>
    /// Validates Place destination on this form-owning stage.
    /// </summary>
    private void EnsureLocalPathDestination(string slotKey)
    {
        if (FindSlot(slotKey) is null)
        {
            throw new DomainException(
                $"Slot '{slotKey}' was not found.",
                StageErrorCodes.SlotNotFound);
        }

        if (_directAssignments.Any(a => string.Equals(a.SlotKey, slotKey, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{slotKey}' already has a direct assignment feed.",
                StageErrorCodes.SlotFeedConflict);
        }
    }

    /// <summary>
    /// Validates Groups Place destination on this form-owning stage.
    /// </summary>
    private void EnsureLocalGroupDestination(GroupId groupId)
    {
        if (FindGroup(groupId) is null)
        {
            throw new DomainException(
                $"Group '{groupId}' was not found.",
                StageErrorCodes.GroupNotFound);
        }
    }

    /// <summary>
    /// Validates local slot/fixture/direct/progression/qualification consistency for Prepare.
    /// Does not require a global feed (inbound Qualification may exist outside this aggregate).
    /// Rejects multiple local feeds on the same slot.
    /// </summary>
    private void EnsureLocalSlotConfigurationForPrepare()
    {
        if (Regulation.ProgressionRules is { } progression)
        {
            foreach (var path in progression.Paths)
            {
                EnsureStructuralConfrontationSource(path.SourcePairKey);

                if (path.Destination.TargetsPopulation)
                {
                    continue;
                }

                if (!path.Destination.StageId.Equals(Id))
                {
                    continue;
                }

                if (path.Destination.TargetsGroup)
                {
                    if (FindGroup(path.Destination.GroupId!.Value) is null)
                    {
                        throw new DomainException(
                            $"Group '{path.Destination.GroupId}' was not found.",
                            StageErrorCodes.GroupNotFound);
                    }
                }
                else if (FindSlot(path.Destination.SlotKey) is null)
                {
                    throw new DomainException(
                        $"Slot '{path.Destination.SlotKey}' was not found.",
                        StageErrorCodes.SlotNotFound);
                }
            }
        }

        if (Regulation.QualificationRules is { } qualification)
        {
            if (qualification.Paths.Any(path => path.Destination.StageId.Equals(Id)))
            {
                throw new DomainException(
                    "Qualification destination cannot target the source stage.",
                    RulesErrorCodes.QualificationRulesInvalid);
            }
        }

        if (_slots.Count == 0)
        {
            return;
        }

        foreach (var assignment in _directAssignments
                     .Select(assignment => new
                     {
                         assignment,
                         slot = FindSlot(assignment.SlotKey) ??
                                throw new DomainException($"Slot '{assignment.SlotKey}' was not found.",
                                    StageErrorCodes.SlotNotFound)
                     })
                     .Where(t => t.slot.EntryId?.Equals(t.assignment.EntryId) != true)
                     .Select(t => t.assignment))
        {
            throw new DomainException(
                $"Direct assignment for slot '{assignment.SlotKey}' is out of sync with slot entry.",
                StageErrorCodes.InvalidConfiguration);
        }

        foreach (var fixture in EnumerateFixtures())
        {
            if (fixture.SlotAKey is not null && FindSlot(fixture.SlotAKey) is null)
            {
                throw new DomainException(
                    $"Slot '{fixture.SlotAKey}' was not found.",
                    StageErrorCodes.SlotNotFound);
            }

            if (fixture.SlotBKey is not null && FindSlot(fixture.SlotBKey) is null)
            {
                throw new DomainException(
                    $"Slot '{fixture.SlotBKey}' was not found.",
                    StageErrorCodes.SlotNotFound);
            }
        }

        foreach (var slot in _slots)
        {
            var localFeedCount = 0;
            if (_directAssignments.Any(a => string.Equals(a.SlotKey, slot.SlotKey, StringComparison.Ordinal)))
            {
                localFeedCount++;
            }

            if (IsSlotFedByLocalProgression(slot.SlotKey))
            {
                localFeedCount++;
            }

            if (localFeedCount > 1)
            {
                throw new DomainException(
                    $"Slot '{slot.SlotKey}' has multiple local feeds.",
                    StageErrorCodes.MultipleFeeds);
            }
        }
    }

    private void EnsureInitialRoundPlayableWhenPositional()
    {
        if (_rounds.Count == 0)
        {
            return;
        }

        var hasSlottedFixtures = EnumerateFixtures().Any(f => f.SlotAKey is not null || f.SlotBKey is not null);
        if (!hasSlottedFixtures)
        {
            return;
        }

        if (CupShape is not null)
        {
            return;
        }

        // Mono-round cups with bracket pairs rely on CupEntryRoundStartRules before Start.
        if (_bracketPairs.Count > 0)
        {
            return;
        }

        var initialRound = _rounds.FirstOrDefault(round => round.CupTreeRoundNumber == 1)
                           ?? _rounds[0];
        var playable = initialRound.Fixtures.Any(IsFixturePlayable);
        if (!playable)
        {
            throw new DomainException(
                "Positional knockout requires at least one playable fixture in the initial round before Start.",
                StageErrorCodes.NotReady);
        }
    }

    private bool SharesEntryUniquenessGroup(Slot slot, string targetSlotKey)
    {
        var target = FindSlot(targetSlotKey);
        return target is not null && slot.EntryUniquenessGroup == target.EntryUniquenessGroup;
    }

    /// <summary>
    /// Whether <paramref name="entryId"/> already occupies another placeable slot in the same uniqueness group.
    /// </summary>
    internal bool IsEntryOccupiedOnAnotherPlaceableSlot(EntryId entryId, string targetSlotKey)
    {
        foreach (var slotKey in PlaceableSlotKeys)
        {
            if (string.Equals(slotKey, targetSlotKey, StringComparison.Ordinal))
            {
                continue;
            }

            if (FindSlot(slotKey) is not { EntryId: { } occupant })
            {
                continue;
            }

            if (!occupant.Equals(entryId))
            {
                continue;
            }

            if (FindSlot(targetSlotKey) is { } target
                && FindSlot(slotKey) is { } other
                && other.EntryUniquenessGroup == target.EntryUniquenessGroup)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsFixturePlayable(Fixture fixture)
    {
        if (fixture.SlotAKey is null || fixture.SlotBKey is null)
        {
            return false;
        }

        var slotA = FindSlot(fixture.SlotAKey);
        var slotB = FindSlot(fixture.SlotBKey);
        return slotA?.EntryId is not null && slotB?.EntryId is not null;
    }

    private void EnsureProgressionThirdPlaceExitForbidden(string sourcePairKey)
    {
        var pair = FindBracketPair(sourcePairKey);
        if (pair?.IsThirdPlace == true)
        {
            throw new DomainException(
                "Progression cannot exit from the third-place confrontation.",
                RulesErrorCodes.ProgressionThirdPlaceExitForbidden);
        }
    }

    private void SyncCrossPhaseProgressionRegistrations(
        ProgressionRules? nextRules,
        IReadOnlyList<Stage> competitionStages)
    {
        var previous = Regulation.ProgressionRules;
        if (previous is not null)
        {
            foreach (var path in previous.Paths)
            {
                if (path.Destination.StageId.Equals(Id) || path.Destination.SlotKey is null)
                {
                    continue;
                }

                var destination = competitionStages.FirstOrDefault(s => s.Id.Equals(path.Destination.StageId));
                destination?.UnregisterInboundProgressionSource(Id, path.Destination.SlotKey);
            }
        }

        if (nextRules is null)
        {
            return;
        }

        foreach (var path in nextRules.Paths)
        {
            if (path.Destination.StageId.Equals(Id) || path.Destination.SlotKey is null)
            {
                continue;
            }

            var destination = competitionStages.FirstOrDefault(s => s.Id.Equals(path.Destination.StageId));
            destination?.RegisterInboundProgressionSource(Id, path.Destination.SlotKey);
        }
    }

    internal void ClearInboundProgressionRegistry() => _inboundProgressionSourceStageIds.Clear();

    internal void RegisterInboundProgressionSource(StageId sourceStageId, string slotKey)
    {
        var key = Slot.NormalizeKey(slotKey);
        if (!_inboundProgressionSourceStageIds.TryGetValue(key, out var sources))
        {
            sources = [];
            _inboundProgressionSourceStageIds[key] = sources;
        }

        sources.Add(sourceStageId);
    }

    internal void UnregisterInboundProgressionSource(StageId sourceStageId, string? slotKey)
    {
        if (slotKey is null)
        {
            return;
        }

        var key = Slot.NormalizeKey(slotKey);
        if (!_inboundProgressionSourceStageIds.TryGetValue(key, out var sources))
        {
            return;
        }

        sources.Remove(sourceStageId);
        if (sources.Count == 0)
        {
            _inboundProgressionSourceStageIds.Remove(key);
        }
    }

    private static IEnumerable<StageId> InboundProgressionSourceStageIds(
        Stage destination,
        string slotKey,
        IReadOnlyList<Stage> competitionStages)
    {
        foreach (var source in competitionStages)
        {
            if (source.Id.Equals(destination.Id)
                || source.Regulation.ProgressionRules is not { } rules)
            {
                continue;
            }

            foreach (var path in rules.Paths)
            {
                if (path.Destination.StageId.Equals(destination.Id)
                    && path.Destination.SlotKey is not null
                    && string.Equals(
                        Slot.NormalizeKey(path.Destination.SlotKey),
                        slotKey,
                        StringComparison.Ordinal))
                {
                    yield return source.Id;
                }
            }
        }
    }

    private void EnsureInboundProgressionContextComplete(string slotKey, IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        var normalized = Slot.NormalizeKey(slotKey);
        var requiredSources = new HashSet<StageId>();

        if (_inboundProgressionSourceStageIds.TryGetValue(normalized, out var registered))
        {
            foreach (var sourceId in registered)
            {
                requiredSources.Add(sourceId);
            }
        }

        foreach (var sourceId in InboundProgressionSourceStageIds(this, normalized, competitionStages))
        {
            requiredSources.Add(sourceId);
        }

        foreach (var sourceId in requiredSources)
        {
            if (competitionStages.Any(stage => stage.Id.Equals(sourceId)))
            {
                continue;
            }

            throw new DomainException(
                "Competition stage context is incomplete.",
                StageErrorCodes.InvalidConfiguration);
        }
    }

    /// <summary>
    /// Rejects cross-phase feeds and placements that target a non-placeable cup slot.
    /// </summary>
    internal void EnsurePlaceableSlotTarget(string slotKey)
    {
        var key = Slot.NormalizeKey(slotKey);
        if (FindSlot(key) is null)
        {
            return;
        }

        if (!IsPlaceableSlot(key))
        {
            throw new DomainException(
                $"Slot '{key}' is not a placeable cup slot.",
                StageErrorCodes.CupBeyondEntryRoundSlot);
        }
    }
}
