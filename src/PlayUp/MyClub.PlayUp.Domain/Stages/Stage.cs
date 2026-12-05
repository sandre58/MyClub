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
public sealed class Stage : AggregateRoot<StageId>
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
    /// Gets structural places per group for Groups form capacity (Places N = groupCount × this).
    /// Independent of DrawRules — Clear Draw must not clear this.
    /// </summary>
    public int? PlacesPerGroup { get; private set; }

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
    /// Replaces draw rules. Draft only (structure locked from Ready).
    /// Clear is refused while any non-cancelled Draw exists.
    /// Replace (non-null) is refused once a non-cancelled Draw has left NotResolved
    /// (Generate consumed the rules for that execution).
    /// </summary>
    /// <param name="drawRules">The new draw rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceDrawRules(DrawRules? drawRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        if (drawRules is null && _draws.Any(draw => draw.Status != DrawStatus.Cancelled))
        {
            throw new DomainException(
                "Cannot clear draw rules while a non-cancelled draw exists.",
                StageErrorCodes.DrawRulesClearBlockedByActiveDraw);
        }

        if (drawRules is not null && HasDrawWithGeneratedResolution())
        {
            throw new DomainException(
                "Cannot replace draw rules after a non-cancelled draw has been generated. Cancel the execution first.",
                StageErrorCodes.DrawRulesReplaceBlockedAfterGenerate);
        }

        Regulation = Regulation.WithDrawRules(drawRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// True when any non-cancelled Draw has left <see cref="DrawResolutionState.NotResolved"/>
    /// (Resolved or NoSolution) — DrawRules are locked for that execution cycle.
    /// </summary>
    private bool HasDrawWithGeneratedResolution() =>
        _draws.Any(draw =>
            draw.Status != DrawStatus.Cancelled
            && draw.Resolution.State != DrawResolutionState.NotResolved);

    /// <summary>
    /// Adds a standing points deduction for an entry (mutable until Completed).
    /// </summary>
    /// <param name="entryId">Targeted competition entry.</param>
    /// <param name="pointsDeducted">Points to deduct (&gt; 0).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="reason">Optional free-text reason (traceability only).</param>
    /// <returns>The created penalty.</returns>
    public Penalty AddPenalty(EntryId entryId, int pointsDeducted, IClock clock, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsurePenaltiesMutable();

        var penalty = new Penalty(PenaltyId.New(), entryId, pointsDeducted, reason);
        _penalties.Add(penalty);
        Raise(new StagePenaltyAdded(Id, penalty.Id, penalty.EntryId, penalty.PointsDeducted, penalty.Reason, clock));
        return penalty;
    }

    /// <summary>
    /// Removes a standing penalty from this stage (delete revocation).
    /// </summary>
    /// <param name="penaltyId">Penalty identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemovePenalty(PenaltyId penaltyId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsurePenaltiesMutable();

        var penalty = FindPenalty(penaltyId)
                      ?? throw new DomainException(
                          $"Penalty '{penaltyId}' was not found.",
                          StageErrorCodes.PenaltyNotFound);

        _penalties.Remove(penalty);
        Raise(new StagePenaltyRemoved(Id, penalty.Id, penalty.EntryId, penalty.PointsDeducted, clock));
    }

    /// <summary>
    /// Finds a penalty by identity, or <see langword="null"/> when absent.
    /// </summary>
    public Penalty? FindPenalty(PenaltyId penaltyId) =>
        _penalties.FirstOrDefault(p => p.Id.Equals(penaltyId));

    /// <summary>
    /// Creates a draft draw with the given resolution kind (inputs configured separately).
    /// </summary>
    /// <param name="kind">Principal resolution kind (immutable for this draw).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created draw.</returns>
    public Draw CreateDraw(DrawResolutionKind kind, IClock clock) =>
        CreateDraw(kind, DrawId.New(), clock);

    /// <summary>
    /// Creates a draft draw with an explicit identity.
    /// </summary>
    /// <param name="kind">Principal resolution kind (immutable for this draw).</param>
    /// <param name="id">The draw identity (must not be empty).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created draw.</returns>
    public Draw CreateDraw(DrawResolutionKind kind, DrawId id, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        if (_draws.Any(draw => draw.Status != DrawStatus.Cancelled))
        {
            throw new DomainException(
                "A phase cannot have more than one non-cancelled draw.",
                StageErrorCodes.NonCancelledDrawAlreadyExists);
        }

        var draw = new Draw(id, kind);
        _draws.Add(draw);
        Raise(new StageDrawCreated(Id, draw.Id, kind, clock));
        return draw;
    }

    /// <summary>
    /// Configures draw inputs (Draft draw only). Sole entry point for Entries / SeedMap / Pot / fixed placements.
    /// </summary>
    public void ConfigureDrawInputs(
        DrawId drawId,
        DrawInputs inputs,
        DrawInputsIntent inputsIntent = DrawInputsIntent.Default)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        EnsureOperationalExitRulesMutable();
        GetDraw(drawId).ConfigureInputs(inputs, inputsIntent);
    }

    /// <summary>
    /// Records a typed resolution matching the draw kind (Draft only).
    /// </summary>
    public void RecordDrawResolution(DrawId drawId, DrawResolution resolution, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(resolution);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        var draw = GetDraw(drawId);
        if (draw.Kind == DrawResolutionKind.Slot
            && resolution.State == DrawResolutionState.Resolved
            && resolution.ResolvedKind == DrawResolutionKind.Slot)
        {
            foreach (var placement in resolution.SlotResults)
            {
                var key = Slot.NormalizeKey(placement.SlotKey);
                if (FindSlot(key) is not null)
                {
                    EnsurePlaceableSlotTarget(key);
                }
            }
        }

        draw.RecordResolution(resolution);
        Raise(new StageDrawResolutionRecorded(Id, drawId, resolution.State, clock));
    }

    /// <summary>
    /// Marks that no admissible solution exists (Draft only; ≠ Cancel).
    /// </summary>
    public void MarkDrawNoSolution(DrawId drawId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        var draw = GetDraw(drawId);
        draw.MarkNoSolution();
        Raise(new StageDrawResolutionRecorded(Id, drawId, DrawResolutionState.NoSolution, clock));
    }

    /// <summary>
    /// Publishes a resolved draw (immutable thereafter). Required before WhoFeeds exposes Draw targets.
    /// </summary>
    public void PublishDraw(DrawId drawId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();

        var draw = GetDraw(drawId);
        draw.Publish();
        Raise(new StageDrawPublished(Id, drawId, clock));
    }

    /// <summary>
    /// Cancels a draw. A new draw is required for a rerun.
    /// </summary>
    public void CancelDraw(DrawId drawId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        var draw = GetDraw(drawId);
        if (draw.Status == DrawStatus.Cancelled)
        {
            return;
        }

        draw.Cancel();
        Raise(new StageDrawCancelled(Id, drawId, clock));
    }

    /// <summary>
    /// Replaces qualification rules. Draft only (structure locked from Ready).
    /// Destinations target peer-stage population or Place — cannot target this stage.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceQualificationRules(QualificationRules? qualificationRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        ApplyQualificationRulesReplacement(qualificationRules, clock);
    }

    /// <summary>
    /// Replaces qualification rules while the stage is <see cref="StageStatus.Draft"/> or
    /// <see cref="StageStatus.Ready"/> (operational exit edit). Caller enforces production and downstream-consumer guards.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceQualificationRulesOperationally(QualificationRules? qualificationRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyQualificationRulesReplacement(qualificationRules, clock);
    }

    /// <summary>
    /// Replaces qualification rules on a non-completed stage after a qualification Apply.
    /// Caller proves the Apply and still enforces downstream-consumer and applied-draw guards.
    /// </summary>
    /// <param name="qualificationRules">The new qualification rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceQualificationRulesAfterAppliedResolution(QualificationRules? qualificationRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (Status is StageStatus.Completed)
        {
            throw new DomainException(
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
                StageErrorCodes.StructureLocked);
        }

        ApplyQualificationRulesReplacement(qualificationRules, clock);
    }

    private void ApplyQualificationRulesReplacement(QualificationRules? qualificationRules, IClock clock)
    {
        if (qualificationRules is not null)
        {
            if (qualificationRules.Paths.Any(path => path.Destination.StageId.Equals(Id)))
            {
                throw new DomainException(
                    "Qualification destination cannot target the source stage.",
                    RulesErrorCodes.QualificationRulesInvalid);
            }
        }

        Regulation = Regulation.WithQualificationRules(qualificationRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces progression rules. Draft only (structure locked from Ready).
    /// Each path source must be a known <see cref="BracketPair.PairKey"/> (Cup structural identity).
    /// Local Place destinations must reference an existing slot and must not conflict with a direct assignment.
    /// Cross-stage Place is allowed when SlotKey exists on the destination stage form (validated at Prepare/Apply).
    /// </summary>
    /// <param name="progressionRules">The new progression rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="competitionStages">Sibling stages for cross-phase slot validation.</param>
    public void ReplaceProgressionRules(
        ProgressionRules? progressionRules,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        ApplyProgressionRulesReplacement(progressionRules, clock, competitionStages);
    }

    /// <summary>
    /// Replaces progression rules while the stage is <see cref="StageStatus.Draft"/> or
    /// <see cref="StageStatus.Ready"/> (operational exit edit). Caller enforces production and downstream-consumer guards.
    /// </summary>
    /// <param name="progressionRules">The new progression rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="competitionStages">Sibling stages for cross-phase slot validation.</param>
    public void ReplaceProgressionRulesOperationally(
        ProgressionRules? progressionRules,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyProgressionRulesReplacement(progressionRules, clock, competitionStages);
    }

    private void ApplyProgressionRulesReplacement(
        ProgressionRules? progressionRules,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (progressionRules is not null)
        {
            foreach (var path in progressionRules.Paths)
            {
                EnsureStructuralConfrontationSource(path.SourcePairKey);
                EnsureProgressionThirdPlaceExitForbidden(path.SourcePairKey);
                EnsureWinnerPathOnChampionshipTerminal(path);

                if (path.Destination.StageId.Equals(Id))
                {
                    throw new DomainException(
                        "Progression destination cannot target the source stage.",
                        RulesErrorCodes.ProgressionSameStageDestination);
                }
            }

            ValidateCrossStageSlotDestinations(progressionRules, competitionStages);
        }

        SyncCrossPhaseProgressionRegistrations(progressionRules, competitionStages);

        void ValidateCrossStageSlotDestinations(ProgressionRules rules, IReadOnlyList<Stage> stages)
        {
            foreach (var path in rules.Paths)
            {
                var destination = path.Destination;
                if (destination.SlotKey is null)
                {
                    continue;
                }

                var destinationStage = stages.FirstOrDefault(s => s.Id.Equals(destination.StageId));
                if (destinationStage is null)
                {
                    throw new DomainException(
                        $"Stage '{destination.StageId}' was not found in the competition context.",
                        StageErrorCodes.InvalidConfiguration);
                }

                var slotKey = Slot.NormalizeKey(destination.SlotKey);
                if (destinationStage.FindSlot(slotKey) is null)
                {
                    throw new DomainException(
                        $"Slot '{slotKey}' was not found.",
                        StageErrorCodes.SlotNotFound);
                }

                if (destinationStage.DirectAssignments.Any(
                        a => string.Equals(a.SlotKey, slotKey, StringComparison.Ordinal)))
                {
                    throw new DomainException(
                        $"Slot '{slotKey}' already has a direct assignment.",
                        StageErrorCodes.SlotFeedConflict);
                }

                destinationStage.EnsurePlaceableSlotTarget(slotKey);
            }
        }

        Regulation = Regulation.WithProgressionRules(progressionRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// Replaces placement award rules. Draft only (structure locked from Ready).
    /// Each path fixture must belong to this stage.
    /// Distinct from <see cref="ReplaceProgressionRules"/> — awards final ranks, does not feed slots.
    /// </summary>
    /// <param name="placementAwardRules">The new placement award rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplacePlacementAwardRules(PlacementAwardRules? placementAwardRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        ApplyPlacementAwardRulesReplacement(placementAwardRules, clock);
    }

    /// <summary>
    /// Replaces placement award rules while the stage is Draft or Ready (operational attribution edit).
    /// </summary>
    /// <param name="placementAwardRules">The new placement award rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplacePlacementAwardRulesOperationally(PlacementAwardRules? placementAwardRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyPlacementAwardRulesReplacement(placementAwardRules, clock);
    }

    private void ApplyPlacementAwardRulesReplacement(PlacementAwardRules? placementAwardRules, IClock clock)
    {
        if (placementAwardRules is not null)
        {
            foreach (var path in placementAwardRules.Paths)
            {
                EnsureStructuralConfrontationSource(
                    path.SourcePairKey,
                    RulesErrorCodes.PlacementAwardRulesInvalid);
            }
        }

        Regulation = Regulation.WithPlacementAwardRules(placementAwardRules);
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
    /// Gets a group by identity.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <returns>The group.</returns>
    public Group GetGroup(GroupId groupId) =>
        _groups.FirstOrDefault(g => g.Id.Equals(groupId))
        ?? throw new DomainException($"Group '{groupId}' was not found.", StageErrorCodes.GroupNotFound);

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
    /// Finds a group by identity, if any.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <returns>The group, or <see langword="null"/>.</returns>
    public Group? FindGroup(GroupId groupId) =>
        _groups.FirstOrDefault(g => g.Id.Equals(groupId));

    /// <summary>
    /// Determines whether a group is present.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <returns><see langword="true"/> if present; otherwise, <see langword="false"/>.</returns>
    public bool HasGroup(GroupId groupId) => FindGroup(groupId) is not null;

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

    /// <summary>
    /// Enables or updates Swiss Kind settings. Pass <see langword="null"/> to clear when history is empty.
    /// </summary>
    /// <param name="settings">Swiss settings, or <see langword="null"/> to clear.</param>
    public void SetSwissSettings(SwissSettings? settings)
    {
        EnsureStructureMutable();

        if (Equals(SwissSettings, settings))
        {
            return;
        }

        if (settings is null)
        {
            if (_swissByeHistory.Count > 0)
            {
                throw new DomainException(
                    "Swiss settings cannot be cleared while bye history exists.",
                    StageErrorCodes.SwissSettingsInvalid);
            }

            SwissSettings = null;
            return;
        }

        EnsureSwissCompositionAllowed();
        var maxByeRound = _swissByeHistory.Count == 0
            ? 0
            : _swissByeHistory.Max(bye => bye.RoundIndex);
        if (settings.RoundCount < maxByeRound)
        {
            throw new DomainException(
                $"Swiss round count cannot be less than highest recorded bye round ({maxByeRound}).",
                StageErrorCodes.SwissSettingsInvalid);
        }

        SwissSettings = settings;
    }

    /// <summary>
    /// Records a Swiss bye for a round. Allowed while Running (GenerateNextRound); not a Fixture/Match.
    /// </summary>
    /// <param name="roundIndex">1-based Swiss round index.</param>
    /// <param name="entryId">Entry receiving the bye.</param>
    public void RecordSwissBye(int roundIndex, EntryId entryId)
    {
        EnsureSwissByeMutable();

        var settings = SwissSettings
                       ?? throw new DomainException(
                           "Swiss bye can only be recorded on a Swiss stage.",
                           StageErrorCodes.SwissByeInvalid);

        if (roundIndex < 1 || roundIndex > settings.RoundCount)
        {
            throw new DomainException(
                $"Swiss bye round index must be between 1 and {settings.RoundCount}.",
                StageErrorCodes.SwissByeInvalid);
        }

        if (_swissByeHistory.Any(bye => bye.RoundIndex == roundIndex))
        {
            throw new DomainException(
                $"Swiss bye already recorded for round {roundIndex}.",
                StageErrorCodes.SwissByeInvalid);
        }

        _swissByeHistory.Add(new SwissBye(roundIndex, entryId));
    }

    /// <summary>
    /// Counts recorded byes for an entry (I6 pairing input).
    /// </summary>
    /// <param name="entryId">Entry identity.</param>
    /// <returns>Number of byes in history.</returns>
    public int CountSwissByes(EntryId entryId) =>
        _swissByeHistory.Count(bye => bye.EntryId.Equals(entryId));

    /// <summary>
    /// Adds the next Swiss Matchday (progressive round). Allowed while Running — does not unlock global structure.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created matchday (number = previous max + 1).</returns>
    public Matchday AddSwissRoundMatchday(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureSwissProgressiveMutable();
        EnsureCanAddMatchday();

        var settings = SwissSettings!;
        var nextNumber = _matchdays.Count == 0 ? 1 : _matchdays.Max(matchday => matchday.Number) + 1;
        if (nextNumber > settings.RoundCount)
        {
            throw new DomainException(
                $"Swiss stage already reached RoundCount {settings.RoundCount}.",
                StageErrorCodes.SwissSettingsInvalid);
        }

        var matchday = new Matchday(MatchdayId.New(), nextNumber);
        _matchdays.Add(matchday);
        Raise(new StageMatchdayAdded(Id, matchday.Id, clock));
        return matchday;
    }

    /// <summary>
    /// Adds a Fixture under a Swiss Matchday while Running (GenerateNextRound).
    /// </summary>
    /// <param name="matchdayId">Target Swiss matchday.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created fixture.</returns>
    public Fixture AddSwissRoundFixture(MatchdayId matchdayId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureSwissProgressiveMutable();

        var matchday = _matchdays.FirstOrDefault(candidate => candidate.Id.Equals(matchdayId))
                       ?? throw new DomainException(
                           $"Matchday '{matchdayId}' was not found.",
                           StageErrorCodes.MatchdayNotFound);

        var fixture = new Fixture(FixtureId.New(), slotAKey: null, slotBKey: null);
        matchday.AddFixture(fixture);
        Raise(new StageFixtureAdded(Id, fixture.Id, clock));
        return fixture;
    }

    /// <summary>
    /// Attaches a Match to a Swiss Fixture while Running (GenerateNextRound). LegIndex 1 only.
    /// </summary>
    /// <param name="fixtureId">Fixture identity.</param>
    /// <param name="matchId">Match identity.</param>
    /// <param name="legIndex">1-based leg index.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void AttachSwissRoundMatch(FixtureId fixtureId, MatchId matchId, int legIndex, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureSwissProgressiveMutable();

        var fixture = GetFixture(fixtureId);
        if (fixture.Contains(matchId))
        {
            return;
        }

        if (HasMatch(matchId))
        {
            throw new DomainException(
                $"Match '{matchId}' is already attached to another fixture.",
                StageErrorCodes.MatchAlreadyAttached);
        }

        fixture.AttachMatch(matchId, legIndex);
        Raise(new StageMatchAttached(Id, fixtureId, matchId, legIndex, clock));
    }

    /// <summary>
    /// Removes one Swiss round (fixtures, matchday, optional bye) while Running.
    /// Does not remove Match aggregates — Application deletes those.
    /// </summary>
    /// <param name="roundNumber">1-based Swiss round / matchday number.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>Distinct match identities that were attached on the removed round.</returns>
    public IReadOnlyList<MatchId> RemoveSwissRoundMaterialization(int roundNumber, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureSwissProgressiveMutable();

        var matchday = _matchdays.FirstOrDefault(candidate => candidate.Number == roundNumber)
                       ?? throw new DomainException(
                           $"Matchday for Swiss round {roundNumber} was not found.",
                           StageErrorCodes.MatchdayNotFound);

        var fixtureIds = matchday.Fixtures.Select(fixture => fixture.Id).ToArray();
        var matchIds = matchday.Fixtures.SelectMany(fixture => fixture.MatchIds).Distinct().ToArray();

        foreach (var fixtureId in fixtureIds)
        {
            RemoveSwissRoundFixture(fixtureId, clock);
        }

        _matchdays.Remove(matchday);
        Raise(new StageMatchdayRemoved(Id, matchday.Id, clock));
        RemoveSwissByeForRound(roundNumber);

        return matchIds;
    }

    /// <summary>
    /// Clears Swiss Kind settings and bye history (Structure reconfigure). Draft/Ready only.
    /// </summary>
    public void ClearSwissConfiguration()
    {
        EnsureStructureMutable();
        _swissByeHistory.Clear();
        SwissSettings = null;
    }

    /// <summary>
    /// Sets or clears structural places-per-group (Groups form capacity). Draft/Ready only.
    /// Independent of <see cref="ReplaceDrawRules"/> — clearing Draw does not clear this value.
    /// </summary>
    /// <remarks>
    /// Non-null requires at least one Group. Clearing (<see langword="null"/>) is always allowed
    /// so Structure Clear can reset capacity after groups are removed.
    /// </remarks>
    /// <param name="placesPerGroup">Places per group (≥ 2), or <see langword="null"/> to clear.</param>
    public void SetPlacesPerGroup(int? placesPerGroup)
    {
        EnsureStructureMutable();

        switch (placesPerGroup)
        {
            case null:
                PlacesPerGroup = null;
                return;
            case < 2:
                throw new DomainException(
                    "Places per group must be at least 2.",
                    StageErrorCodes.InvalidConfiguration);
            default:
                if (_groups.Count == 0)
                {
                    throw new DomainException(
                        "Places per group requires at least one group.",
                        StageErrorCodes.PlacesPerGroupNotApplicable);
                }

                PlacesPerGroup = placesPerGroup;
                break;
        }
    }

    /// <summary>
    /// Adds a group to the stage.
    /// </summary>
    /// <param name="name">The group name.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created group.</returns>
    public Group AddGroup(string name, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        EnsureCanAddGroup();

        var group = new Group(GroupId.New(), name);
        _groups.Add(group);
        Raise(new StageGroupAdded(Id, group.Id, clock));
        return group;
    }

    /// <summary>
    /// Removes a group from the stage.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveGroup(GroupId groupId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        var group = GetGroup(groupId);
        _groups.Remove(group);
        Raise(new StageGroupRemoved(Id, groupId, clock));
    }

    /// <summary>
    /// Renames a group. No-op when the normalized name is unchanged.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="name">The new name.</param>
    public void RenameGroup(GroupId groupId, string name)
    {
        EnsureStructureMutable();
        GetGroup(groupId).Rename(name);
    }

    /// <summary>
    /// Assigns an entry to a group. Application validates that the entry belongs to the competition.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Accepted for callers that already hold match snapshots. An add does not rewrite an existing determination.
    /// </param>
    public void AssignEntryToGroup(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        _ = materializedParticipants;
        EnsureOperationalExitRulesMutable();

        var owningGroup = _groups.FirstOrDefault(g => g.Contains(entryId));
        if (owningGroup?.Id.Equals(groupId) == true)
        {
            return;
        }

        EnsureEntryGroupPlacementNotResolutionLocked(entryId);
        if (owningGroup is not null)
        {
            throw new DomainException(
                $"Entry '{entryId}' is already assigned to another group.",
                StageErrorCodes.DuplicateEntry);
        }

        var group = GetGroup(groupId);
        EnsureGroupHasCapacityForNewMember(group, entryId);
        group.Assign(entryId);
    }

    /// <summary>
    /// Manual assignment: the entry must already belong to the phase composition.
    /// Draw apply keeps calling <see cref="AssignEntryToGroup"/>, which does not repeat this check.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    public void AssignManualEntryToGroup(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        EnsureManualAssignAllowed(groupId, entryId, materializedParticipants);
        var owningGroup = _groups.FirstOrDefault(group => group.Contains(entryId));
        if (owningGroup?.Id.Equals(groupId) == true)
        {
            return;
        }

        AssignEntryToGroup(groupId, entryId, materializedParticipants);
    }

    /// <summary>
    /// Replaces the occupant of a group seat with another entry. The seat index is kept.
    /// The occupant loses resolution provenance. The replacement receives none.
    /// Same member, or an absent occupant whose replacement is already in the group, is a no-op.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="currentEntryId">The occupant.</param>
    /// <param name="replacementEntryId">The entry that takes the seat.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    public void ReplaceManualEntryInGroup(
        GroupId groupId,
        EntryId currentEntryId,
        EntryId replacementEntryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        var group = FindGroup(groupId);
        if (group?.Contains(currentEntryId) == true
            && currentEntryId.Equals(replacementEntryId))
        {
            return;
        }

        if (group?.Contains(currentEntryId) == false
            && group.Contains(replacementEntryId))
        {
            return;
        }

        if (FindManualClearRefusal(groupId, currentEntryId) is { } clear)
        {
            throw new DomainException(ManualClearRefusalMessage(clear, groupId, currentEntryId), clear);
        }

        if (FindManualAssignRefusal(
                groupId,
                replacementEntryId,
                materializedParticipants,
                ignoreCapacity: true) is { } incoming)
        {
            throw new DomainException(
                ManualAssignRefusalMessage(incoming, groupId, replacementEntryId),
                incoming);
        }

        var target = GetGroup(groupId);
        if (target.Contains(replacementEntryId))
        {
            throw new DomainException(
                $"Entry '{replacementEntryId}' is already assigned to this group.",
                StageErrorCodes.DuplicateEntry);
        }

        target.Replace(currentEntryId, replacementEntryId);
        RemoveGroupResolutionProvenanceIfPresent(groupId, currentEntryId);
    }

    /// <summary>
    /// Places every entry in <paramref name="entryIds"/> at the end of the group, in list order.
    /// An entry already in the group is skipped and does not consume a place.
    /// Validates the whole list before any membership change.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryIds">Entries in the order they should be appended.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    public void AssignManualEntriesToGroup(
        GroupId groupId,
        IReadOnlyList<EntryId> entryIds,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        if (PlacesPerGroup is not { } capacity || capacity < 1)
        {
            throw new DomainException(
                "A group lot requires PlacesPerGroup of at least 1.",
                StageErrorCodes.InvalidConfiguration);
        }

        var group = FindGroup(groupId)
                    ?? throw new DomainException(
                        $"Group '{groupId}' was not found.",
                        StageErrorCodes.GroupNotFound);
        var simulated = group.EntryIds.Count;
        var accepted = new List<EntryId>();
        foreach (var entryId in entryIds)
        {
            if (group.Contains(entryId) || accepted.Contains(entryId))
            {
                if (FindManualAssignRefusal(
                        groupId,
                        entryId,
                        materializedParticipants,
                        ignoreCapacity: true) is { } presentRefusal)
                {
                    throw new DomainException(
                        ManualAssignRefusalMessage(presentRefusal, groupId, entryId),
                        presentRefusal);
                }

                continue;
            }

            if (FindManualAssignRefusal(
                    groupId,
                    entryId,
                    materializedParticipants,
                    simulated) is { } refusal)
            {
                throw new DomainException(ManualAssignRefusalMessage(refusal, groupId, entryId), refusal);
            }

            accepted.Add(entryId);
            simulated++;
        }

        foreach (var entryId in accepted)
        {
            AssignManualEntryToGroup(groupId, entryId, materializedParticipants);
        }
    }

    /// <summary>
    /// Replaces the whole group membership with <paramref name="ordered"/>.
    /// Resolution provenance is cleared for removed entries. Caller has already evaluated every guard.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="ordered">Members in their final order.</param>
    public void ApplyManualGroupMembership(GroupId groupId, IReadOnlyList<EntryId> ordered)
    {
        ArgumentNullException.ThrowIfNull(ordered);
        var group = GetGroup(groupId);
        var next = ordered.ToHashSet();
        foreach (var entryId in group.EntryIds)
        {
            if (!next.Contains(entryId))
            {
                RemoveGroupResolutionProvenanceIfPresent(groupId, entryId);
            }
        }

        group.ReplaceMembership(ordered);
    }

    /// <summary>
    /// Gets the first refusal code of a manual group assignment, or <see langword="null"/> when it would succeed.
    /// A same-group membership is a success. Does not mutate and does not throw.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    /// <param name="projectedMemberCount">
    /// Member count used for the capacity check instead of the current group size.
    /// Ignored when the entry is already in the group.
    /// </param>
    /// <param name="ignoreCapacity">
    /// Skips <see cref="StageErrorCodes.GroupFull"/>. Used by a seat replacement, which does not consume a place.
    /// </param>
    /// <returns>The domain refusal code, or <see langword="null"/>.</returns>
    public string? FindManualAssignRefusal(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null,
        int? projectedMemberCount = null,
        bool ignoreCapacity = false)
    {
        if (_compositionEntries.All(entry => !entry.EntryId.Equals(entryId)))
        {
            return StageErrorCodes.GroupAssignmentEntryNotInComposition;
        }

        var owningGroup = _groups.FirstOrDefault(group => group.Contains(entryId));
        if (owningGroup?.Id.Equals(groupId) == true)
        {
            return null;
        }

        if (TargetGroupHasAttachedMatch(groupId, materializedParticipants ?? []))
        {
            return StageErrorCodes.GroupAssignLockedByGroupMatches;
        }

        if (FindOperationalExitRulesRefusal() is { } lifecycle)
        {
            return lifecycle;
        }

        if (HasQualificationOrProgressionGroupPlacement(entryId))
        {
            return StageErrorCodes.GroupPlacementResolutionLocked;
        }

        if (owningGroup is not null)
        {
            return StageErrorCodes.DuplicateEntry;
        }

        var group = FindGroup(groupId);
        if (group is null)
        {
            return StageErrorCodes.GroupNotFound;
        }

        return ignoreCapacity
            ? null
            : FindGroupCapacityRefusal(group, entryId, projectedMemberCount);
    }

    /// <summary>
    /// Gets the lifecycle refusal for manual group placement, or <see langword="null"/> in Draft and Ready.
    /// Does not mutate. This is the same check as operational exit-rules mutability.
    /// </summary>
    /// <returns><see cref="StageErrorCodes.StructureLocked"/>, or <see langword="null"/>.</returns>
    public string? FindManualPlacementLifecycleRefusal() => FindOperationalExitRulesRefusal();

    /// <summary>
    /// Gets the refusal of an empty seat when the entry that would be placed is not known.
    /// Covers the target-group match, the lifecycle, a missing group, and capacity.
    /// Entry-specific checks are skipped. Does not mutate.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    /// <returns>The domain refusal code, or <see langword="null"/>.</returns>
    public string? FindManualAssignSeatRefusal(
        GroupId groupId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        if (TargetGroupHasAttachedMatch(groupId, materializedParticipants ?? []))
        {
            return StageErrorCodes.GroupAssignLockedByGroupMatches;
        }

        if (FindOperationalExitRulesRefusal() is { } lifecycle)
        {
            return lifecycle;
        }

        var group = FindGroup(groupId);
        return group is null ? StageErrorCodes.GroupNotFound : FindGroupCapacityRefusal(group, entryId: null);
    }

    /// <summary>
    /// Removes an entry from a group.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Accepted for callers that already hold match snapshots. Manual clear refuses when the stage
    /// has any attached match, so the snapshots are not used to attribute that match.
    /// </param>
    public void RemoveEntryFromGroup(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        _ = materializedParticipants;
        EnsureManualClearAllowed(groupId, entryId);
        var group = GetGroup(groupId);
        group.Remove(entryId);
        RemoveGroupResolutionProvenanceIfPresent(groupId, entryId);
    }

    /// <summary>
    /// Gets the first refusal code of a manual group clear, or <see langword="null"/> when it would succeed.
    /// Does not mutate and does not throw.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <returns>The domain refusal code, or <see langword="null"/>.</returns>
    public string? FindManualClearRefusal(GroupId groupId, EntryId entryId)
    {
        if (FindOperationalExitRulesRefusal() is { } lifecycle)
        {
            return lifecycle;
        }

        var group = FindGroup(groupId);
        if (group is null)
        {
            return StageErrorCodes.GroupNotFound;
        }

        if (!group.Contains(entryId))
        {
            return StageErrorCodes.EntryNotFound;
        }

        if (_groupResolutionProvenances.Any(row =>
                row.GroupId.Equals(groupId)
                && row.EntryId.Equals(entryId)
                && row.ProvenanceKind is ResolutionProvenanceKind.Qualification
                    or ResolutionProvenanceKind.Progression))
        {
            return StageErrorCodes.GroupPlacementResolutionLocked;
        }

        return StageHasAttachedMatch()
            ? StageErrorCodes.GroupClearLockedByStageMatches
            : null;
    }

    /// <summary>
    /// Gets the message for a manual assign refusal code. Does not mutate.
    /// </summary>
    /// <param name="code">The refusal code.</param>
    /// <param name="groupId">The target group.</param>
    /// <param name="entryId">The entry.</param>
    /// <returns>The domain message for <paramref name="code"/>.</returns>
    public string DescribeManualAssignRefusal(string code, GroupId groupId, EntryId entryId) =>
        ManualAssignRefusalMessage(code, groupId, entryId);

    /// <summary>
    /// Gets the message for a manual clear refusal code. Does not mutate.
    /// </summary>
    /// <param name="code">The refusal code.</param>
    /// <param name="groupId">The target group.</param>
    /// <param name="entryId">The entry.</param>
    /// <returns>The domain message for <paramref name="code"/>.</returns>
    public string DescribeManualClearRefusal(string code, GroupId groupId, EntryId entryId) =>
        ManualClearRefusalMessage(code, groupId, entryId);

    /// <summary>
    /// Removes an entry from a group on behalf of a draw (apply move or release). Draft or Ready.
    /// </summary>
    /// <param name="groupId">The group identity.</param>
    /// <param name="entryId">The entry identity.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for group determination coherence.
    /// </param>
    public void RemoveDrawEntryFromGroup(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        EnsureOperationalExitRulesMutable();

        var group = GetGroup(groupId);
        if (!group.Contains(entryId))
        {
            throw new DomainException(
                $"Entry '{entryId}' was not found in group '{groupId}'.",
                StageErrorCodes.EntryNotFound);
        }

        MaterializedOpponentCoherence.EnsureEntryNotBoundToAttachedMatch(
            this,
            entryId,
            materializedParticipants ?? []);

        group.Remove(entryId);
    }

    /// <summary>
    /// Adds a positional slot. Draft only.
    /// </summary>
    /// <param name="slotKey">Business slot key unique within the stage.</param>
    /// <returns>The created slot.</returns>
    public Slot AddSlot(string slotKey)
    {
        EnsureStructureMutable();
        EnsureNotSwiss("Slots");

        var key = Slot.NormalizeKey(slotKey);
        if (_slots.Any(s => string.Equals(s.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot key '{key}' already exists.",
                StageErrorCodes.DuplicateSlotKey);
        }

        var slot = new Slot(key);
        if (CupShape is not null)
        {
            slot.AssignEntryUniquenessGroup(CupTreeSlotOccupancyRound.ResolveGroup(key));
        }

        _slots.Add(slot);
        return slot;
    }

    /// <summary>
    /// Removes a slot when it is not referenced by direct assignment, local progression,
    /// local qualification, fixture slots, or a bracket pair.
    /// </summary>
    /// <param name="slotKey">The slot key to remove.</param>
    /// <param name="competitionStages">Sibling stages whose outbound progression may reference this slot.</param>
    public void RemoveSlot(string slotKey, IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        EnsureStructureMutable();

        var key = Slot.NormalizeKey(slotKey);
        EnsureInboundProgressionContextComplete(key, competitionStages);
        var slot = FindSlot(key)
                   ?? throw new DomainException($"Slot '{key}' was not found.", StageErrorCodes.SlotNotFound);

        if (_directAssignments.Any(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{key}' is referenced by a direct assignment.",
                StageErrorCodes.SlotReferenced);
        }

        if (IsSlotReferencedByLocalProgression(key)
            || IsSlotReferencedByFixture(key)
            || IsSlotReferencedByBracketPair(key)
            || IsSlotReferencedByInboundProgression(key, competitionStages))
        {
            throw new DomainException(
                $"Slot '{key}' is still referenced.",
                StageErrorCodes.SlotReferenced);
        }

        _slots.Remove(slot);
        _inboundProgressionSourceStageIds.Remove(key);
    }

    /// <summary>
    /// Removes a slot during a structure rebuild after clearing inbound progression targets.
    /// </summary>
    /// <param name="slotKey">The slot key to remove.</param>
    /// <param name="competitionStages">All competition stages loaded for the rebuild.</param>
    /// <param name="clock">Clock for domain events.</param>
    internal void RemoveSlotForStructureRebuild(
        string slotKey,
        IReadOnlyList<Stage> competitionStages,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);
        ClearInboundProgressionSlotTargets(slotKey, competitionStages, clock);
        RemoveSlot(slotKey, competitionStages);
    }

    /// <summary>
    /// Clears progression paths on peer stages that target <paramref name="slotKey"/> on this stage.
    /// </summary>
    internal void ClearInboundProgressionSlotTargets(
        string slotKey,
        IReadOnlyList<Stage> competitionStages,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        var key = Slot.NormalizeKey(slotKey);
        foreach (var peer in competitionStages)
        {
            if (peer.Regulation.ProgressionRules is not { } rules)
            {
                continue;
            }

            var kept = rules.Paths
                .Where(path =>
                    !(path.Destination.StageId.Equals(Id)
                      && path.Destination.SlotKey is not null
                      && string.Equals(path.Destination.SlotKey, key, StringComparison.Ordinal)))
                .Select(static path => path.Copy())
                .ToArray();
            if (kept.Length == rules.Paths.Count)
            {
                continue;
            }

            peer.ReplaceProgressionRules(
                kept.Length == 0 ? null : new ProgressionRules(kept),
                clock,
                competitionStages);
        }
    }

    /// <summary>
    /// Finds a bracket pair by persistent key.
    /// </summary>
    /// <param name="pairKey">The pair key (e.g. P1).</param>
    /// <returns>The pair when found; otherwise <see langword="null"/>.</returns>
    public BracketPair? FindBracketPair(string pairKey)
    {
        var key = BracketPair.NormalizePairKey(pairKey);
        return _bracketPairs.FirstOrDefault(p => string.Equals(p.PairKey, key, StringComparison.Ordinal));
    }

    /// <summary>
    /// Replaces the stage bracket pairs. Draft only (structure locked from Ready).
    /// Rejects when an existing fixture references a pair key that would be removed.
    /// </summary>
    /// <param name="pairs">The new pair set (may be empty).</param>
    public void ReplaceBracketPairs(IReadOnlyList<BracketPair> pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        EnsureStructureMutable();

        var pairKeys = new HashSet<string>(StringComparer.Ordinal);
        var coveredSlots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in pairs)
        {
            if (!pairKeys.Add(pair.PairKey))
            {
                throw new DomainException(
                    $"Duplicate BracketPair key '{pair.PairKey}'.",
                    StageErrorCodes.InvalidConfiguration);
            }

            EnsureBracketPairSlotExists(pair.SlotAKey);
            EnsureBracketPairSlotExists(pair.SlotBKey);

            if (!coveredSlots.Add(pair.SlotAKey))
            {
                throw new DomainException(
                    $"Slot '{pair.SlotAKey}' is referenced by more than one BracketPair.",
                    StageErrorCodes.InvalidConfiguration);
            }

            if (!coveredSlots.Add(pair.SlotBKey))
            {
                throw new DomainException(
                    $"Slot '{pair.SlotBKey}' is referenced by more than one BracketPair.",
                    StageErrorCodes.InvalidConfiguration);
            }
        }

        EnsureNoReferencedBracketPairRemoved(pairKeys);

        _bracketPairs.Clear();
        _bracketPairs.AddRange(pairs);
    }

    /// <summary>
    /// Clears all bracket pairs. Draft only (structure locked from Ready).
    /// </summary>
    public void ClearBracketPairs() => ReplaceBracketPairs([]);

    /// <summary>
    /// Seeds mono-round entry pairs from current slots in structural order.
    /// </summary>
    public void SeedEntryRoundBracketPairs() =>
        ReplaceBracketPairs(BracketPair.CreateEntryRoundPairs([.. _slots.Select(s => s.SlotKey)]));

    /// <summary>
    /// Rebuilds a multi-round cup tree in Draft (no attached matches).
    /// </summary>
    /// <param name="shape">Validated tree definition.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="competitionStages">Competition stages for cross-phase slot removal guards.</param>
    public void MaterializeCupTree(CupShape shape, IClock clock, IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(competitionStages);
        EnsureStructureMutable();
        EnsureNoAttachedMatchesForCupShapeEdit();
        CupShape = null;

        var plan = CupTreeMaterializer.Plan(shape);
        foreach (var round in _rounds.ToList())
        {
            RemoveRound(round.Id, clock);
        }

        ClearBracketPairs();

        foreach (var slot in _slots.ToList())
        {
            if (_directAssignments.Any(a => string.Equals(a.SlotKey, slot.SlotKey, StringComparison.Ordinal)))
            {
                ClearSlotAssignment(slot.SlotKey);
            }

            RemoveSlotForStructureRebuild(slot.SlotKey, competitionStages, clock);
        }

        foreach (var (roundNumber, roundName) in plan.Rounds.OrderByDescending(static round => round.RoundNumber))
        {
            var round = AddRound(roundName, clock);
            round.AssignCupTreeRoundNumber(roundNumber);
        }

        foreach (var slotKey in plan.SlotKeys)
        {
            var slot = AddSlot(slotKey);
            slot.AssignEntryUniquenessGroup(CupTreeSlotOccupancyRound.ResolveGroup(slotKey));
        }

        ReplaceBracketPairs(plan.BracketPairs);
        CupShape = shape;
    }

    /// <summary>
    /// Updates round count or third-place on an existing tree while preserving entry-round places.
    /// </summary>
    /// <param name="shape">New shape; first-round confrontation count must match the current tree.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="competitionStages">Competition stages for cross-phase slot removal guards.</param>
    public void ReplaceCupTreeShape(
        CupShape shape,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(competitionStages);
        EnsureStructureMutable();
        EnsureNoAttachedMatchesForCupShapeEdit();

        if (CupShape is null)
        {
            throw new DomainException(
                "Cup shape edit requires a persisted cup tree.",
                StageErrorCodes.InvalidConfiguration);
        }

        if (CupShape.FirstRoundConfrontations != shape.FirstRoundConfrontations)
        {
            throw new DomainException(
                "Changing first-round confrontations requires a structure rebuild.",
                StageErrorCodes.StructureLocked);
        }

        var preservedAssignments = _directAssignments
            .Where(a => CupShape.IsEntryRoundSlotKey(a.SlotKey, CupShape.EntrySlotCount))
            .ToList();

        MaterializeCupTree(shape, clock, competitionStages);

        foreach (var assignment in preservedAssignments)
        {
            AssignEntryToSlot(assignment.SlotKey, assignment.EntryId, competitionStages);
        }
    }

    /// <summary>
    /// Clears persisted cup shape metadata (structure rebuild).
    /// </summary>
    public void ClearCupShape() => CupShape = null;

    /// <summary>
    /// Appends canonical bracket pairs without structure mutability (Ready-safe add-only repair).
    /// Caller must supply pairs validated by <see cref="CupCanonicalBracketPairEnsurer"/>.
    /// </summary>
    /// <param name="pairs">Pairs to append; each key must be absent and slots must not already belong to a pair.</param>
    public void AppendCanonicalBracketPairs(IReadOnlyList<BracketPair> pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        if (pairs.Count == 0)
        {
            return;
        }

        foreach (var pair in pairs)
        {
            if (FindBracketPair(pair.PairKey) is not null)
            {
                throw new DomainException(
                    $"BracketPair '{pair.PairKey}' already exists.",
                    StageErrorCodes.InvalidConfiguration);
            }

            EnsureBracketPairSlotExists(pair.SlotAKey);
            EnsureBracketPairSlotExists(pair.SlotBKey);

            if (IsSlotReferencedByBracketPair(pair.SlotAKey)
                || IsSlotReferencedByBracketPair(pair.SlotBKey))
            {
                throw new DomainException(
                    $"Cannot append BracketPair '{pair.PairKey}' because a slot is already paired.",
                    StageErrorCodes.InvalidConfiguration);
            }

            _bracketPairs.Add(pair);
        }
    }

    /// <summary>
    /// Adds a resolved entry to the phase population from progression.
    /// Does not touch slots or <see cref="DirectAssignment"/>. Idempotent when already present.
    /// Allowed under the same mutability as dynamic slot resolution (Draft/Ready/Running/Suspended).
    /// </summary>
    /// <param name="entryId">Resolved competition entry.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="provenance">Resolution provenance witness for this Apply.</param>
    public void AddResolvedPopulationEntry(
        EntryId entryId,
        IClock clock,
        ResolutionProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(provenance);
        EnsureResolutionMutable();

        var existingIndex = _compositionEntries.FindIndex(entry => entry.EntryId.Equals(entryId));
        if (existingIndex >= 0)
        {
            _compositionEntries[existingIndex] =
                _compositionEntries[existingIndex].WithResolutionProvenance(provenance);
            return;
        }

        _compositionEntries.Add(new CompositionEntry(entryId).WithResolutionProvenance(provenance));
        Raise(new StageCompositionEntriesReplaced(Id, clock));
    }

    /// <summary>
    /// Removes one resolved population entry. Affectation authoring is left untouched.
    /// Allowed under the same mutability as dynamic resolution.
    /// </summary>
    /// <param name="entryId">Entry that leaves the population.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">Attached matches used to refuse a withdrawal that would leave a produced match.</param>
    public void RemoveResolvedPopulationEntry(
        EntryId entryId,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (_compositionEntries.All(entry => !entry.EntryId.Equals(entryId))
            && _groups.All(group => !group.Contains(entryId)))
        {
            return;
        }

        EnsureResolutionMutable();
        ClearMembershipOnWithdrawal(entryId, materializedParticipants ?? []);
        if (_compositionEntries.RemoveAll(entry => entry.EntryId.Equals(entryId)) > 0)
        {
            Raise(new StageCompositionEntriesReplaced(Id, clock));
        }
    }

    /// <summary>
    /// Removes a dynamically resolved group member and its resolution provenance.
    /// Allowed under the same mutability as dynamic resolution.
    /// </summary>
    /// <param name="groupId">Group that currently holds the entry.</param>
    /// <param name="entryId">Entry that leaves the group.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none).
    /// </param>
    public void RemoveResolvedGroupEntry(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        EnsureResolutionMutable();
        var group = FindGroup(groupId)
                    ?? throw new DomainException($"Group '{groupId}' was not found.", StageErrorCodes.GroupNotFound);
        if (!group.Contains(entryId))
        {
            _groupResolutionProvenances.RemoveAll(row =>
                row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));
            return;
        }

        MaterializedOpponentCoherence.EnsureEntryNotBoundToAttachedMatch(
            this,
            entryId,
            materializedParticipants ?? []);

        group.Remove(entryId);
        _groupResolutionProvenances.RemoveAll(row =>
            row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));
    }

    /// <summary>
    /// Adds a resolved population entry without provenance (legacy test/helper path — prefer the overload with provenance).
    /// </summary>
    public void AddResolvedPopulationEntry(EntryId entryId, IClock clock) =>
        AddResolvedPopulationEntry(entryId, clock, ResolutionProvenance.NonVerifiee());

    /// <summary>
    /// Records ForForm Apply provenance (path → entry). Upserts by fingerprint — idempotent rejeu.
    /// Does not address RosterPlace. Allowed under the same mutability as population resolution.
    /// </summary>
    /// <param name="pathFingerprint">Stable ForForm path key (<see cref="FormPathResolutionKey"/>).</param>
    /// <param name="entryId">Materialised entry.</param>
    public void RecordFormPathResolution(string pathFingerprint, EntryId entryId)
    {
        EnsureResolutionMutable();

        var existingIndex = _formPathResolutions.FindIndex(r => r.PathFingerprint == pathFingerprint);
        if (existingIndex >= 0)
        {
            if (_formPathResolutions[existingIndex].EntryId.Equals(entryId))
            {
                return;
            }

            _formPathResolutions[existingIndex] = new FormPathResolution(pathFingerprint, entryId);
            return;
        }

        _formPathResolutions.Add(new FormPathResolution(pathFingerprint, entryId));
    }

    /// <summary>
    /// Drops one ForForm or population path witness. Absent fingerprints are ignored.
    /// Allowed under <see cref="EnsureResolutionMutable"/>, including while the phase is Running.
    /// </summary>
    /// <param name="pathFingerprint">Stable path key (<see cref="FormPathResolutionKey"/>).</param>
    public void RemoveFormPathResolution(string pathFingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pathFingerprint);
        EnsureResolutionMutable();
        _formPathResolutions.RemoveAll(resolution => resolution.PathFingerprint == pathFingerprint);
    }

    /// <summary>
    /// Replaces the Affectation authoring set and syncs runtime membership by diff.
    /// Never replaces <see cref="CompositionEntries"/> wholesale — Apply-resolved entries remain.
    /// Allowed in Draft only (structure locked from Ready). Duplicates rejected; order preserved.
    /// </summary>
    /// <param name="entryIds">Authoring entry identities (may be empty to clear Affectation).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required when membership shrinks.
    /// </param>
    public void ReplaceAffectationAuthoring(
        IReadOnlyList<EntryId> entryIds,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        ApplyAffectationAuthoringReplacement(entryIds, clock, materializedParticipants);
    }

    /// <summary>
    /// Replaces Affectation authoring while <see cref="StageStatus.Draft"/> or <see cref="StageStatus.Ready"/>.
    /// Caller enforces the production freeze. No downstream-consumer exit guard.
    /// </summary>
    /// <param name="entryIds">Authoring entry identities (may be empty to clear Affectation).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required when membership shrinks.
    /// </param>
    public void ReplaceAffectationAuthoringOperationally(
        IReadOnlyList<EntryId> entryIds,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(entryIds);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        ApplyAffectationAuthoringReplacement(entryIds, clock, materializedParticipants);
    }

    private void ApplyAffectationAuthoringReplacement(
        IReadOnlyList<EntryId> entryIds,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants)
    {
        var distinct = new List<EntryId>(entryIds.Count);
        var seen = new HashSet<EntryId>();
        foreach (var entryId in entryIds)
        {
            if (!seen.Add(entryId))
            {
                throw new DomainException(
                    $"Entry '{entryId}' is duplicated in the Affectation authoring set.",
                    StageErrorCodes.DuplicateEntry);
            }

            distinct.Add(entryId);
        }

        if (_affectationAuthoring.Count == distinct.Count
            && _affectationAuthoring.Select(entry => entry.EntryId).SequenceEqual(distinct))
        {
            return;
        }

        var previous = _affectationAuthoring.Select(entry => entry.EntryId).ToHashSet();
        var next = distinct.ToHashSet();
        var withdrawn = previous.Where(id => !next.Contains(id)).ToList();
        var snapshots = materializedParticipants ?? [];
        foreach (var entryId in withdrawn)
        {
            EnsureCompositionWithdrawalAllowed(entryId, snapshots);
        }

        _affectationAuthoring.Clear();
        foreach (var entryId in distinct)
        {
            _affectationAuthoring.Add(new CompositionEntry(entryId));
        }

        Raise(new StageAffectationAuthoringReplaced(Id, clock));

        var compositionChanged = false;
        foreach (var removed in withdrawn)
        {
            if (_compositionEntries.RemoveAll(entry => entry.EntryId.Equals(removed)) > 0)
            {
                compositionChanged = true;
            }

            ClearMembershipOnWithdrawal(removed, snapshots);
        }

        foreach (var added in next.Where(id => !previous.Contains(id)))
        {
            if (_compositionEntries.Any(entry => entry.EntryId.Equals(added)))
            {
                continue;
            }

            _compositionEntries.Add(new CompositionEntry(added));
            compositionChanged = true;
        }

        if (compositionChanged)
        {
            Raise(new StageCompositionEntriesReplaced(Id, clock));
        }
    }

    /// <summary>
    /// Clears Affectation authoring, runtime membership, and ForForm provenances (Structure rebuild).
    /// Draft/Ready only.
    /// </summary>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">Attached matches used to refuse a withdrawal that would leave a produced match.</param>
    public void ClearCompositionEntries(
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var grouped = _groups.SelectMany(group => group.EntryIds).Distinct().ToList();
        if (_affectationAuthoring.Count == 0
            && _compositionEntries.Count == 0
            && _formPathResolutions.Count == 0
            && grouped.Count == 0)
        {
            return;
        }

        EnsureStructureMutable();
        var snapshots = materializedParticipants ?? [];
        foreach (var entryId in grouped)
        {
            EnsureCompositionWithdrawalAllowed(entryId, snapshots);
        }

        foreach (var entryId in grouped)
        {
            ClearMembershipOnWithdrawal(entryId, snapshots);
        }

        var hadAffectation = _affectationAuthoring.Count > 0;
        var hadComposition = _compositionEntries.Count > 0;
        _affectationAuthoring.Clear();
        _compositionEntries.Clear();
        _formPathResolutions.Clear();

        if (hadAffectation)
        {
            Raise(new StageAffectationAuthoringReplaced(Id, clock));
        }

        if (hadComposition)
        {
            Raise(new StageCompositionEntriesReplaced(Id, clock));
        }
    }

    /// <summary>
    /// Removes an entry from Affectation authoring and runtime membership when present
    /// (hard-delete of a competition entry). Drops provenances that pointed at that entry.
    /// </summary>
    /// <remarks>
    /// Definitive deletion of a competition entry is not a composition withdrawal: group membership
    /// is cleared even when qualification or progression sealed the placement, and even when the
    /// entry is only still in a group. Attached-match coherence is not re-checked here; the entry
    /// is leaving the competition.
    /// </remarks>
    /// <param name="entryId">Entry identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveCompositionEntryIfPresent(EntryId entryId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var hadAffectation = _affectationAuthoring.Any(entry => entry.EntryId.Equals(entryId));
        var hadEntry = _compositionEntries.Any(entry => entry.EntryId.Equals(entryId));
        var hadResolution = _formPathResolutions.Any(resolution => resolution.EntryId.Equals(entryId));
        var owningGroup = _groups.FirstOrDefault(group => group.Contains(entryId));
        if (!hadAffectation && !hadEntry && !hadResolution && owningGroup is null)
        {
            return;
        }

        EnsureStructureMutable();
        if (owningGroup is not null)
        {
            RemoveGroupMembershipIgnoringResolutionGuards(owningGroup.Id, entryId, []);
        }

        _formPathResolutions.RemoveAll(resolution => resolution.EntryId.Equals(entryId));
        if (hadAffectation)
        {
            _affectationAuthoring.RemoveAll(entry => entry.EntryId.Equals(entryId));
            Raise(new StageAffectationAuthoringReplaced(Id, clock));
        }

        if (!hadEntry)
        {
            return;
        }

        _compositionEntries.RemoveAll(entry => entry.EntryId.Equals(entryId));
        Raise(new StageCompositionEntriesReplaced(Id, clock));
    }

    /// <summary>
    /// Assigns an entry directly to a slot (configuration + synchronized resolution).
    /// Requires the entry to already belong to the stage population (no auto-admit).
    /// </summary>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="entryId">Entry identity.</param>
    /// <param name="competitionStages">Sibling stages for inbound progression feed checks.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for Cup opponent coherence.
    /// </param>
    public void AssignEntryToSlot(
        string slotKey,
        EntryId entryId,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(competitionStages);
        EnsureOperationalExitRulesMutable();

        var key = Slot.NormalizeKey(slotKey);
        EnsureInboundProgressionContextComplete(key, competitionStages);
        var slot = FindSlot(key)
                   ?? throw new DomainException($"Slot '{key}' was not found.", StageErrorCodes.SlotNotFound);
        EnsurePlaceableSlotTarget(key);

        if (_compositionEntries.All(entry => !entry.EntryId.Equals(entryId)))
        {
            throw new DomainException(
                $"Entry '{entryId}' is not in the stage population.",
                StageErrorCodes.EntryNotInPopulation);
        }

        if (IsSlotFedByLocalProgression(key) || IsSlotFedByInboundProgression(key, competitionStages))
        {
            throw new DomainException(
                $"Slot '{key}' already has a declarative progression feed.",
                StageErrorCodes.SlotFeedConflict);
        }

        var occupyingSlot = _slots.FirstOrDefault(s =>
            s.EntryId is { } occupied
            && occupied.Equals(entryId)
            && SharesEntryUniquenessGroup(s, key));
        if (occupyingSlot is not null && !string.Equals(occupyingSlot.SlotKey, key, StringComparison.Ordinal))
        {
            throw new DomainException(
                $"Entry '{entryId}' already occupies slot '{occupyingSlot.SlotKey}'.",
                StageErrorCodes.DuplicateEntry);
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        proposed[key] = entryId;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        var existingIndex = _directAssignments.FindIndex(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal));
        var assignment = new DirectAssignment(key, entryId);
        if (existingIndex >= 0)
        {
            _directAssignments[existingIndex] = assignment;
        }
        else
        {
            _directAssignments.Add(assignment);
        }

        slot.SetEntry(entryId, ResolutionProvenance.Directe(key, entryId));
    }

    /// <summary>
    /// Clears a direct assignment and the slot's resolved entry.
    /// </summary>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for Cup opponent coherence.
    /// </param>
    public void ClearSlotAssignment(
        string slotKey,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        EnsureOperationalExitRulesMutable();

        var key = Slot.NormalizeKey(slotKey);
        var slot = FindSlot(key)
                   ?? throw new DomainException($"Slot '{key}' was not found.", StageErrorCodes.SlotNotFound);

        var index = _directAssignments.FindIndex(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal));
        if (index < 0)
        {
            // Direct clear only — do not wipe EntryId resolved by future Appliers / Draw.
            return;
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        proposed[key] = null;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        _directAssignments.RemoveAt(index);
        slot.ClearEntry();
    }

    /// <summary>
    /// Resolves a slot occupant dynamically without creating or modifying a <see cref="DirectAssignment"/>.
    /// </summary>
    /// <remarks>
    /// Resolution mutation (not structure): allowed in Draft, Ready, Running, and Suspended; forbidden when Completed.
    /// Does not demote Ready to Draft. A DirectAssignment on the target slot yields <see cref="StageErrorCodes.SlotFeedConflict"/>.
    /// When the entry already occupies another slot of this stage, that slot is cleared and emits its own event.
    /// Validates final simulated BracketPair occupants against attached match participants.
    /// </remarks>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="entryId">Resolved entry identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="provenance">Resolution provenance witness for this Apply.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for Cup opponent coherence.
    /// </param>
    public void ApplyResolvedEntry(
        string slotKey,
        EntryId entryId,
        IClock clock,
        ResolutionProvenance provenance,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(provenance);
        EnsureResolutionMutable();

        var key = Slot.NormalizeKey(slotKey);
        var slot = FindSlot(key)
                   ?? throw new DomainException($"Slot '{key}' was not found.", StageErrorCodes.SlotNotFound);

        if (_directAssignments.Exists(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{key}' is owned by a direct assignment and cannot receive a dynamic resolution.",
                StageErrorCodes.SlotFeedConflict);
        }

        if (slot.EntryId is { } current && current.Equals(entryId))
        {
            slot.SetEntry(entryId, provenance);
            return;
        }

        var occupyingSlot = _slots.FirstOrDefault(other =>
            other.EntryId is { } occupied
            && occupied.Equals(entryId)
            && SharesEntryUniquenessGroup(other, key));
        if (occupyingSlot is not null && !string.Equals(occupyingSlot.SlotKey, key, StringComparison.Ordinal))
        {
            if (CupShape is not null)
            {
                throw new DomainException(
                    $"Entry '{entryId}' already occupies slot '{occupyingSlot.SlotKey}'.",
                    StageErrorCodes.DuplicateEntry);
            }
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        if (CupShape is null)
        {
            foreach (var other in _slots)
            {
                if (!ReferenceEquals(other, slot)
                    && other.EntryId is { } occupied
                    && occupied.Equals(entryId)
                    && SharesEntryUniquenessGroup(other, key))
                {
                    proposed[other.SlotKey] = null;
                }
            }
        }

        proposed[key] = entryId;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        if (CupShape is null)
        {
            foreach (var other in _slots.Where(other => !ReferenceEquals(other, slot)))
            {
                if (other.EntryId is not { } occupied
                    || !occupied.Equals(entryId)
                    || !SharesEntryUniquenessGroup(other, key))
                {
                    continue;
                }

                other.ClearEntry();
                Raise(new StageSlotOccupantChanged(Id, other.SlotKey, occupied, entryId: null, clock));
            }
        }

        var previousEntryId = slot.EntryId;
        slot.SetEntry(entryId, provenance);
        Raise(new StageSlotOccupantChanged(Id, key, previousEntryId, entryId, clock));
    }

    /// <summary>
    /// Resolves a slot occupant without provenance (legacy test/helper path — prefer the overload with provenance).
    /// </summary>
    public void ApplyResolvedEntry(
        string slotKey,
        EntryId entryId,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants) =>
        ApplyResolvedEntry(slotKey, entryId, clock, ResolutionProvenance.NonVerifiee(), materializedParticipants);

    /// <summary>
    /// Resolves a slot occupant without provenance (legacy test/helper path — prefer the overload with provenance).
    /// </summary>
    public void ApplyResolvedEntry(string slotKey, EntryId entryId, IClock clock) =>
        ApplyResolvedEntry(slotKey, entryId, clock, ResolutionProvenance.NonVerifiee(), materializedParticipants: null);

    /// <summary>
    /// Resolves group membership dynamically (Groups A1 Placement) under resolution mutability.
    /// </summary>
    /// <remarks>
    /// Mirrors <see cref="AssignEntryToGroup"/> membership invariants (at most one group per entry;
    /// same-group is a no-op; other-group throws <see cref="StageErrorCodes.DuplicateEntry"/>)
    /// but does <strong>not</strong> require structure mutability and does not demote Ready.
    /// Do not call <see cref="AssignEntryToGroup"/> from Qual/Prog Apply — that path is Draw/structure only.
    /// </remarks>
    /// <param name="groupId">Target group identity.</param>
    /// <param name="entryId">Resolved entry identity.</param>
    /// <param name="provenance">Resolution provenance witness for this Apply.</param>
    /// <param name="materializedParticipants">
    /// Accepted for callers that already hold match snapshots. An add does not rewrite an existing determination.
    /// </param>
    public void ApplyResolvedGroupEntry(
        GroupId groupId,
        EntryId entryId,
        ResolutionProvenance provenance,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        _ = materializedParticipants;
        EnsureResolutionMutable();

        var group = FindGroup(groupId)
                    ?? throw new DomainException($"Group '{groupId}' was not found.", StageErrorCodes.GroupNotFound);

        var owningGroup = _groups.FirstOrDefault(g => g.Contains(entryId));
        if (owningGroup is not null)
        {
            if (owningGroup.Id.Equals(groupId))
            {
                UpsertGroupResolutionProvenance(groupId, entryId, provenance);
                return;
            }

            throw new DomainException(
                $"Entry '{entryId}' is already assigned to another group.",
                StageErrorCodes.DuplicateEntry);
        }

        EnsureGroupHasCapacityForNewMember(group, entryId);
        group.Assign(entryId);
        UpsertGroupResolutionProvenance(groupId, entryId, provenance);
    }

    private void UpsertGroupResolutionProvenance(
        GroupId groupId,
        EntryId entryId,
        ResolutionProvenance provenance)
    {
        var index = _groupResolutionProvenances.FindIndex(row =>
            row.GroupId.Equals(groupId) && row.EntryId.Equals(entryId));
        if (index >= 0)
        {
            _groupResolutionProvenances[index] = new GroupResolutionProvenance(groupId, entryId, provenance);
            return;
        }

        _groupResolutionProvenances.Add(new GroupResolutionProvenance(groupId, entryId, provenance));
    }

    /// <summary>
    /// Writes slot resolution provenance without changing the occupant (historical rattrapage).
    /// </summary>
    public void WriteSlotResolutionProvenance(string slotKey, ResolutionProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        var key = Slot.NormalizeKey(slotKey);
        var slot = FindSlot(key)
                   ?? throw new DomainException($"Slot '{key}' was not found.", StageErrorCodes.SlotNotFound);
        if (slot.EntryId is not { } occupant)
        {
            return;
        }

        slot.SetEntry(occupant, provenance);
    }

    /// <summary>
    /// Writes composition resolution provenance without changing membership (historical rattrapage).
    /// </summary>
    public void WriteCompositionResolutionProvenance(EntryId entryId, ResolutionProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        var index = _compositionEntries.FindIndex(entry => entry.EntryId.Equals(entryId));
        if (index < 0)
        {
            return;
        }

        _compositionEntries[index] = _compositionEntries[index].WithResolutionProvenance(provenance);
    }

    /// <summary>
    /// Writes group resolution provenance without changing membership (historical rattrapage).
    /// </summary>
    public void WriteGroupResolutionProvenance(
        GroupId groupId,
        EntryId entryId,
        ResolutionProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        var group = FindGroup(groupId);
        if (group?.Contains(entryId) != true)
        {
            return;
        }

        UpsertGroupResolutionProvenance(groupId, entryId, provenance);
    }

    /// <summary>
    /// Resolves group membership without provenance (legacy test/helper path — prefer the overload with provenance).
    /// </summary>
    public void ApplyResolvedGroupEntry(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null) =>
        ApplyResolvedGroupEntry(groupId, entryId, ResolutionProvenance.NonVerifiee(), materializedParticipants);

    /// <summary>
    /// Clears a dynamically resolved slot occupant without affecting <see cref="DirectAssignment"/>.
    /// </summary>
    /// <remarks>
    /// Same mutability rules as slot resolution apply. No-op when already vacant.
    /// A DirectAssignment on the target slot yields <see cref="StageErrorCodes.SlotFeedConflict"/>.
    /// </remarks>
    /// <param name="slotKey">Target slot key.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">
    /// Participant snapshots of matches attached on this stage (empty when none). Required for Cup opponent coherence.
    /// </param>
    public void ClearResolvedEntry(
        string slotKey,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureResolutionMutable();

        var key = Slot.NormalizeKey(slotKey);
        var slot = FindSlot(key)
                   ?? throw new DomainException($"Slot '{key}' was not found.", StageErrorCodes.SlotNotFound);

        if (_directAssignments.Exists(a => string.Equals(a.SlotKey, key, StringComparison.Ordinal)))
        {
            throw new DomainException(
                $"Slot '{key}' is owned by a direct assignment and cannot receive a dynamic resolution.",
                StageErrorCodes.SlotFeedConflict);
        }

        if (slot.EntryId is null)
        {
            return;
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        proposed[key] = null;
        MaterializedOpponentCoherence.EnsureCupPairsCoherent(
            this,
            proposed,
            materializedParticipants ?? []);

        var previousEntryId = slot.EntryId;
        slot.ClearEntry();
        Raise(new StageSlotOccupantChanged(Id, key, previousEntryId, entryId: null, clock));
    }

    /// <summary>
    /// Finds a slot by key.
    /// </summary>
    /// <param name="slotKey">The slot key.</param>
    /// <returns>The slot, or <see langword="null"/>.</returns>
    public Slot? FindSlot(string? slotKey)
    {
        var key = Slot.NormalizeKey(slotKey ?? string.Empty);
        return _slots.FirstOrDefault(s => string.Equals(s.SlotKey, key, StringComparison.Ordinal));
    }

    /// <summary>
    /// Arranges groups in the given order. No-op when the order is unchanged.
    /// </summary>
    /// <param name="orderedGroupIds">A permutation of current group identities.</param>
    public void ArrangeGroups(IReadOnlyList<GroupId> orderedGroupIds)
    {
        ArgumentNullException.ThrowIfNull(orderedGroupIds);
        EnsureStructureMutable();
        EnsurePermutation(orderedGroupIds, _groups.ConvertAll(g => g.Id));

        if (_groups.Select(g => g.Id).SequenceEqual(orderedGroupIds))
        {
            return;
        }

        var map = _groups.ToDictionary(g => g.Id);
        _groups.Clear();
        foreach (var id in orderedGroupIds)
        {
            _groups.Add(map[id]);
        }
    }

    /// <summary>
    /// Adds a round to the stage; the round TieFormat stays <see langword="null"/> until explicitly set.
    /// </summary>
    /// <param name="name">The round name.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created round.</returns>
    public Round AddRound(string name, IClock clock) =>
        AddRound(name, tieFormat: null, clock);

    /// <summary>
    /// Adds a round with an explicit tie format (or <see langword="null"/> to inherit the stage default).
    /// </summary>
    /// <param name="name">The round name.</param>
    /// <param name="tieFormat">The tie format to materialize, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created round.</returns>
    public Round AddRound(string name, TieFormat? tieFormat, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        EnsureCanAddRound();

        var round = new Round(RoundId.New(), name, tieFormat?.Copy());
        _rounds.Add(round);

        // Becoming knockout: standing capacity is removed with the topology change.
        if (Regulation.StandingRules is not null)
        {
            Regulation = Regulation.WithStandingRules(null);
            Raise(new StageRegulationReplaced(Id, clock));
        }

        EnsureStandingRulesInvariant();
        Raise(new StageRoundAdded(Id, round.Id, clock));
        return round;
    }

    /// <summary>
    /// Replaces the tie format of a round. Draft always when structure is mutable; Ready only
    /// when there is no effective change (see <see cref="EnsureTieFormatMutationAllowed"/>).
    /// The Application layer refuses Ready stages with attached matches via
    /// <c>Application.TieFormatFrozenByMatches</c>.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <param name="tieFormat">The new tie format, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceRoundTieFormat(RoundId roundId, TieFormat? tieFormat, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);

        EnsureTieFormatMutationAllowed(
            replaceDefault: false,
            defaultTieFormat: null,
            roundEdits: new Dictionary<RoundId, TieFormat?> { [roundId] = tieFormat });

        round.ReplaceTieFormat(tieFormat?.Copy());
        Raise(new StageRoundTieFormatReplaced(Id, roundId, clock));
    }

    private static readonly IReadOnlyDictionary<RoundId, TieFormat?> EmptyRoundTieEdits =
        new Dictionary<RoundId, TieFormat?>();

    private bool AllEffectiveTieFormatsUnchanged(
        bool replaceDefault,
        TieFormat? replacementDefault,
        IReadOnlyDictionary<RoundId, TieFormat?> roundEdits)
    {
        var regulationAfter = replaceDefault
            ? Regulation.WithTieFormat(replacementDefault)
            : Regulation;

        if (!Equals(ResolveEffectiveDefault(Regulation), ResolveEffectiveDefault(regulationAfter)))
        {
            return false;
        }

        foreach (var round in _rounds)
        {
            var before = ResolveEffectiveTieFormat(round, Regulation);
            TieFormat after;
            if (roundEdits.TryGetValue(round.Id, out var edited))
            {
                var stageDefault = replaceDefault
                    ? ResolveEffectiveDefault(regulationAfter)
                    : ResolveEffectiveDefault(Regulation);
                after = TieFormat.ResolveEffective(edited, stageDefault);
            }
            else
            {
                after = ResolveEffectiveTieFormat(round, regulationAfter);
            }

            if (!Equals(before, after))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Removes a round from the stage.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveRound(RoundId roundId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);

        _rounds.Remove(round);
        Raise(new StageRoundRemoved(Id, roundId, clock));
    }

    /// <summary>
    /// Renames a round. No-op when the normalized name is unchanged.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <param name="name">The new name.</param>
    public void RenameRound(RoundId roundId, string name)
    {
        EnsureStructureMutable();

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);
        round.Rename(name);
    }

    /// <summary>
    /// Arranges rounds in the given order. No-op when the order is unchanged.
    /// </summary>
    /// <param name="orderedRoundIds">A permutation of current round identities.</param>
    public void ArrangeRounds(IReadOnlyList<RoundId> orderedRoundIds)
    {
        ArgumentNullException.ThrowIfNull(orderedRoundIds);
        EnsureStructureMutable();
        EnsurePermutation(orderedRoundIds, _rounds.ConvertAll(r => r.Id));

        if (_rounds.Select(r => r.Id).SequenceEqual(orderedRoundIds))
        {
            return;
        }

        var map = _rounds.ToDictionary(r => r.Id);
        _rounds.Clear();
        foreach (var id in orderedRoundIds)
        {
            _rounds.Add(map[id]);
        }
    }

    /// <summary>
    /// Adds a matchday to the stage.
    /// </summary>
    /// <param name="number">The 1-based matchday number.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created matchday.</returns>
    public Matchday AddMatchday(int number, IClock clock) =>
        AddMatchdayInternal(number, clock, forMatchProduction: false);

    /// <summary>
    /// Adds a matchday while materializing matches (Ready or Draft). Not for structure authoring.
    /// </summary>
    /// <param name="number">The 1-based matchday number.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created matchday.</returns>
    public Matchday AddMatchdayForMatchProduction(int number, IClock clock) =>
        AddMatchdayInternal(number, clock, forMatchProduction: true);

    private Matchday AddMatchdayInternal(int number, IClock clock, bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionAddAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        EnsureCanAddMatchday();

        var matchday = new Matchday(MatchdayId.New(), number);
        _matchdays.Add(matchday);
        Raise(new StageMatchdayAdded(Id, matchday.Id, clock));
        return matchday;
    }

    /// <summary>
    /// Removes a matchday from the stage.
    /// </summary>
    /// <param name="matchdayId">The matchday identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveMatchday(MatchdayId matchdayId, IClock clock) =>
        RemoveMatchdayInternal(matchdayId, clock, forMatchProduction: false);

    /// <summary>
    /// Removes a matchday while dematerializing matches (Ready or Draft).
    /// </summary>
    public void RemoveMatchdayForMatchProduction(MatchdayId matchdayId, IClock clock) =>
        RemoveMatchdayInternal(matchdayId, clock, forMatchProduction: true);

    private void RemoveMatchdayInternal(MatchdayId matchdayId, IClock clock, bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionRemoveAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var matchday = _matchdays.FirstOrDefault(m => m.Id.Equals(matchdayId))
                       ?? throw new DomainException(
                           $"Matchday '{matchdayId}' was not found.",
                           StageErrorCodes.MatchdayNotFound);

        _matchdays.Remove(matchday);
        Raise(new StageMatchdayRemoved(Id, matchdayId, clock));
    }

    /// <summary>
    /// Arranges matchdays in the given order. No-op when the order is unchanged.
    /// </summary>
    /// <param name="orderedMatchdayIds">A permutation of current matchday identities.</param>
    public void ArrangeMatchdays(IReadOnlyList<MatchdayId> orderedMatchdayIds)
    {
        ArgumentNullException.ThrowIfNull(orderedMatchdayIds);
        EnsureStructureMutable();
        EnsurePermutation(orderedMatchdayIds, _matchdays.ConvertAll(m => m.Id));

        if (_matchdays.Select(m => m.Id).SequenceEqual(orderedMatchdayIds))
        {
            return;
        }

        var map = _matchdays.ToDictionary(m => m.Id);
        _matchdays.Clear();
        foreach (var id in orderedMatchdayIds)
        {
            _matchdays.Add(map[id]);
        }
    }

    /// <summary>
    /// Adds a fixture under a round.
    /// </summary>
    /// <param name="roundId">The round identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="slotAKey">Optional bracket slot A.</param>
    /// <param name="slotBKey">Optional bracket slot B.</param>
    /// <param name="bracketPairKey">Optional structural bracket pair key.</param>
    /// <returns>The created fixture.</returns>
    public Fixture AddFixture(
        RoundId roundId,
        IClock clock,
        string? slotAKey = null,
        string? slotBKey = null,
        string? bracketPairKey = null) =>
        AddFixtureOnRoundInternal(roundId, clock, slotAKey, slotBKey, bracketPairKey, forMatchProduction: false);

    /// <inheritdoc cref="AddFixture(RoundId, IClock, string?, string?, string?)"/>
    public Fixture AddFixtureForMatchProduction(
        RoundId roundId,
        IClock clock,
        string? slotAKey = null,
        string? slotBKey = null,
        string? bracketPairKey = null) =>
        AddFixtureOnRoundInternal(roundId, clock, slotAKey, slotBKey, bracketPairKey, forMatchProduction: true);

    private Fixture AddFixtureOnRoundInternal(
        RoundId roundId,
        IClock clock,
        string? slotAKey,
        string? slotBKey,
        string? bracketPairKey,
        bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionAddAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var round = _rounds.FirstOrDefault(r => r.Id.Equals(roundId))
                    ?? throw new DomainException($"Round '{roundId}' was not found.", StageErrorCodes.RoundNotFound);

        EnsureSlotKeysExist(slotAKey, slotBKey);
        EnsureFixtureBracketPairBinding(slotAKey, slotBKey, bracketPairKey);
        var fixture = new Fixture(FixtureId.New(), slotAKey, slotBKey, bracketPairKey);
        round.AddFixture(fixture);
        Raise(new StageFixtureAdded(Id, fixture.Id, clock));
        return fixture;
    }

    /// <summary>
    /// Adds a fixture under a matchday.
    /// </summary>
    /// <param name="matchdayId">The matchday identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="slotAKey">Optional bracket slot A.</param>
    /// <param name="slotBKey">Optional bracket slot B.</param>
    /// <param name="bracketPairKey">Optional structural bracket pair key.</param>
    /// <returns>The created fixture.</returns>
    public Fixture AddFixture(
        MatchdayId matchdayId,
        IClock clock,
        string? slotAKey = null,
        string? slotBKey = null,
        string? bracketPairKey = null) =>
        AddFixtureOnMatchdayInternal(matchdayId, clock, slotAKey, slotBKey, bracketPairKey, forMatchProduction: false);

    /// <inheritdoc cref="AddFixture(MatchdayId, IClock, string?, string?, string?)"/>
    public Fixture AddFixtureForMatchProduction(
        MatchdayId matchdayId,
        IClock clock,
        string? slotAKey = null,
        string? slotBKey = null,
        string? bracketPairKey = null) =>
        AddFixtureOnMatchdayInternal(matchdayId, clock, slotAKey, slotBKey, bracketPairKey, forMatchProduction: true);

    private Fixture AddFixtureOnMatchdayInternal(
        MatchdayId matchdayId,
        IClock clock,
        string? slotAKey,
        string? slotBKey,
        string? bracketPairKey,
        bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionAddAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var matchday = _matchdays.FirstOrDefault(m => m.Id.Equals(matchdayId))
                       ?? throw new DomainException(
                           $"Matchday '{matchdayId}' was not found.",
                           StageErrorCodes.MatchdayNotFound);

        EnsureSlotKeysExist(slotAKey, slotBKey);
        EnsureFixtureBracketPairBinding(slotAKey, slotBKey, bracketPairKey);
        var fixture = new Fixture(FixtureId.New(), slotAKey, slotBKey, bracketPairKey);
        matchday.AddFixture(fixture);
        Raise(new StageFixtureAdded(Id, fixture.Id, clock));
        return fixture;
    }

    /// <summary>
    /// Binds or clears bracket slot keys on a fixture.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="slotAKey">Optional bracket slot A.</param>
    /// <param name="slotBKey">Optional bracket slot B.</param>
    public void ReplaceFixtureSlots(FixtureId fixtureId, string? slotAKey, string? slotBKey)
    {
        EnsureStructureMutable();

        var fixture = GetFixture(fixtureId);
        EnsureSlotKeysExist(slotAKey, slotBKey);
        fixture.BindSlots(slotAKey, slotBKey);
    }

    /// <summary>
    /// Removes a fixture from the stage.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveFixture(FixtureId fixtureId, IClock clock) =>
        RemoveFixtureInternal(fixtureId, clock, forMatchProduction: false);

    /// <summary>
    /// Removes a fixture while dematerializing matches (Ready or Draft).
    /// </summary>
    public void RemoveFixtureForMatchProduction(FixtureId fixtureId, IClock clock) =>
        RemoveFixtureInternal(fixtureId, clock, forMatchProduction: true);

    private void RemoveFixtureInternal(FixtureId fixtureId, IClock clock, bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionRemoveAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var fixture = GetFixture(fixtureId);
        var matchIds = fixture.MatchIds.ToArray();

        if (_rounds.Any(round => round.RemoveFixture(fixtureId)))
        {
            ClearMatchPlacements(matchIds);
            Raise(new StageFixtureRemoved(Id, fixtureId, clock));
            return;
        }

        if (!_matchdays.Any(matchday => matchday.RemoveFixture(fixtureId))) return;
        ClearMatchPlacements(matchIds);
        Raise(new StageFixtureRemoved(Id, fixtureId, clock));
    }

    /// <summary>
    /// Attaches a match identity to a fixture with an explicit leg index.
    /// No-op when already on that fixture.
    /// Application validates that the match belongs to this stage (<c>Match.StageId</c>).
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="matchId">The match identity.</param>
    /// <param name="legIndex">1-based confrontation leg index.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void AttachMatch(FixtureId fixtureId, MatchId matchId, int legIndex, IClock clock) =>
        AttachMatchInternal(fixtureId, matchId, legIndex, clock, forMatchProduction: false);

    /// <summary>
    /// Attaches a match while materializing (Ready or Draft).
    /// </summary>
    public void AttachMatchForMatchProduction(
        FixtureId fixtureId,
        MatchId matchId,
        int legIndex,
        IClock clock) =>
        AttachMatchInternal(fixtureId, matchId, legIndex, clock, forMatchProduction: true);

    private void AttachMatchInternal(
        FixtureId fixtureId,
        MatchId matchId,
        int legIndex,
        IClock clock,
        bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionAddAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var fixture = GetFixture(fixtureId);
        if (fixture.Contains(matchId))
        {
            return;
        }

        if (HasMatch(matchId))
        {
            throw new DomainException(
                $"Match '{matchId}' is already attached to another fixture.",
                StageErrorCodes.MatchAlreadyAttached);
        }

        fixture.AttachMatch(matchId, legIndex);
        Raise(new StageMatchAttached(Id, fixtureId, matchId, legIndex, clock));
    }

    /// <summary>
    /// Detaches a match identity from a fixture.
    /// </summary>
    /// <param name="fixtureId">The fixture identity.</param>
    /// <param name="matchId">The match identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void DetachMatch(FixtureId fixtureId, MatchId matchId, IClock clock) =>
        DetachMatchInternal(fixtureId, matchId, clock, forMatchProduction: false);

    /// <summary>
    /// Detaches a match while adjusting materialization (Ready or Draft).
    /// </summary>
    public void DetachMatchForMatchProduction(FixtureId fixtureId, MatchId matchId, IClock clock) =>
        DetachMatchInternal(fixtureId, matchId, clock, forMatchProduction: true);

    private void DetachMatchInternal(
        FixtureId fixtureId,
        MatchId matchId,
        IClock clock,
        bool forMatchProduction)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (forMatchProduction)
        {
            EnsureMatchProductionRemoveAllowed();
        }
        else
        {
            EnsureStructureMutable();
        }

        var fixture = GetFixture(fixtureId);
        if (!fixture.Contains(matchId))
        {
            throw new DomainException(
                $"Match '{matchId}' is not attached to fixture '{fixtureId}'.",
                StageErrorCodes.MatchNotAttached);
        }

        fixture.DetachMatch(matchId);
        ClearMatchPlacement(matchId);
        Raise(new StageMatchDetached(Id, fixtureId, matchId, clock));
    }

    /// <summary>
    /// Materializes calendar placements from a successful schedule resolution.
    /// Prefights all invariants, then upserts <paramref name="targets"/> atomically.
    /// Placements outside <paramref name="targets"/> (Fixed) are left unchanged;
    /// if present in <paramref name="placements"/> they must match the current Stage state.
    /// Idempotent when the same target placements are reapplied.
    /// Does not re-run scheduling constraints (authority remains <c>ScheduleGenerator</c>).
    /// </summary>
    /// <param name="placements">Assignments from a Success schedule (typically Fixed ∪ Targets).</param>
    /// <param name="targets">Match identities authorized for write/replace.</param>
    public void ApplyMatchPlacements(
        IReadOnlyList<MatchPlacement> placements,
        IReadOnlyList<MatchId> targets)
    {
        ArgumentNullException.ThrowIfNull(placements);
        ArgumentNullException.ThrowIfNull(targets);

        if (targets.Distinct().Count() != targets.Count)
        {
            throw new DomainException(
                "Target match identities cannot contain duplicates.",
                StageErrorCodes.MatchPlacementInvalid);
        }

        if (placements.Select(p => p.MatchId).Distinct().Count() != placements.Count)
        {
            throw new DomainException(
                "Schedule placements must have unique match identities.",
                StageErrorCodes.MatchPlacementInvalid);
        }

        var byMatchId = placements.ToDictionary(p => p.MatchId);
        var targetSet = targets.ToHashSet();

        foreach (var targetId in targets)
        {
            if (!byMatchId.ContainsKey(targetId))
            {
                throw new DomainException(
                    $"Target match '{targetId}' is missing from the schedule placements.",
                    StageErrorCodes.MatchPlacementInvalid);
            }

            if (!HasMatch(targetId))
            {
                throw new DomainException(
                    $"Match '{targetId}' is not attached to this stage.",
                    StageErrorCodes.MatchPlacementInvalid);
            }
        }

        foreach (var placement in placements)
        {
            if (targetSet.Contains(placement.MatchId))
            {
                continue;
            }

            // Fixed claim inside the schedule payload.
            if (!HasMatch(placement.MatchId))
            {
                throw new DomainException(
                    $"Fixed match '{placement.MatchId}' is not attached to this stage.",
                    StageErrorCodes.MatchPlacementInvalid);
            }

            var current = FindMatchPlacement(placement.MatchId);
            if (current is null
                || current.Start != placement.Start
                || !current.ResourceId.Equals(placement.ResourceId))
            {
                throw new DomainException(
                    $"Fixed placement for match '{placement.MatchId}' diverges from the stage.",
                    StageErrorCodes.MatchPlacementInvalid);
            }
        }

        foreach (var targetId in targets)
        {
            UpsertMatchPlacement(byMatchId[targetId]);
        }
    }

    /// <summary>
    /// Tries to get the materialized placement for a match.
    /// </summary>
    public bool TryGetMatchPlacement(MatchId matchId, out MatchPlacement placement)
    {
        var found = FindMatchPlacement(matchId);
        if (found is null)
        {
            placement = null!;
            return false;
        }

        placement = found;
        return true;
    }

    private MatchPlacement? FindMatchPlacement(MatchId matchId) =>
        _matchPlacements.Find(p => p.MatchId.Equals(matchId));

    private void UpsertMatchPlacement(MatchPlacement placement)
    {
        var index = _matchPlacements.FindIndex(p => p.MatchId.Equals(placement.MatchId));
        if (index < 0)
        {
            _matchPlacements.Add(placement);
        }
        else
        {
            _matchPlacements[index] = placement;
        }
    }

    private void ClearMatchPlacement(MatchId matchId)
    {
        var index = _matchPlacements.FindIndex(p => p.MatchId.Equals(matchId));
        if (index >= 0)
        {
            _matchPlacements.RemoveAt(index);
        }
    }

    private void ClearMatchPlacements(IEnumerable<MatchId> matchIds)
    {
        foreach (var matchId in matchIds)
        {
            ClearMatchPlacement(matchId);
        }
    }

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
    public void Start(IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStatus(StageStatus.Ready, "Stage can only be started from Ready.");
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

    private void EnsurePenaltiesMutable()
    {
        if (Status is StageStatus.Completed)
        {
            throw new DomainException(
                $"Penalties cannot be modified when status is '{Status}'.",
                StageErrorCodes.InvalidTransition);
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

    /// <summary>
    /// Counts every stored member, including one that is no longer in the composition.
    /// Policy-4 withdrawal removes that membership; a leftover member still occupies a place.
    /// Readiness counts only members that are still in the composition.
    /// </summary>
    private void EnsureGroupHasCapacityForNewMember(Group group, EntryId entryId)
    {
        if (PlacesPerGroup is not { } capacity || capacity < 1)
        {
            return;
        }

        var current = group.EntryIds.Count;
        if (group.Contains(entryId))
        {
            return;
        }

        if (current >= capacity)
        {
            throw new DomainException(
                $"Group '{group.Id}' already has {capacity} entries (PlacesPerGroup).",
                StageErrorCodes.GroupFull);
        }
    }

    private bool StageHasAttachedMatch() =>
        _matchdays.SelectMany(matchday => matchday.Fixtures).Any(fixture => fixture.Attachments.Count > 0)
        || _rounds.SelectMany(round => round.Fixtures).Any(fixture => fixture.Attachments.Count > 0);

    /// <summary>
    /// A match belongs to a group when both participants are current members of that group.
    /// Group fixtures do not store a group identity.
    /// </summary>
    private bool TargetGroupHasAttachedMatch(
        GroupId groupId,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        var group = FindGroup(groupId);
        if (group is null)
        {
            return false;
        }

        var members = group.EntryIds.ToHashSet();
        foreach (var snapshot in materializedParticipants)
        {
            if (!HasMatch(snapshot.MatchId))
            {
                continue;
            }

            if (snapshot is { HomeEntryId: { } home, AwayEntryId: { } away }
                && members.Contains(home)
                && members.Contains(away))
            {
                return true;
            }
        }

        return false;
    }

    private void EnsureManualAssignAllowed(
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? materializedParticipants)
    {
        if (FindManualAssignRefusal(groupId, entryId, materializedParticipants) is { } code)
        {
            throw new DomainException(ManualAssignRefusalMessage(code, groupId, entryId), code);
        }
    }

    private void EnsureManualClearAllowed(GroupId groupId, EntryId entryId)
    {
        if (FindManualClearRefusal(groupId, entryId) is { } code)
        {
            throw new DomainException(ManualClearRefusalMessage(code, groupId, entryId), code);
        }
    }

    private string ManualAssignRefusalMessage(string code, GroupId groupId, EntryId entryId) =>
        code switch
        {
            StageErrorCodes.GroupAssignmentEntryNotInComposition =>
                $"Entry '{entryId}' is not in the stage population.",
            StageErrorCodes.GroupAssignLockedByGroupMatches =>
                $"Cannot assign an entry to group '{groupId}': that group already has an attached match.",
            StageErrorCodes.StructureLocked =>
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
            StageErrorCodes.GroupPlacementResolutionLocked =>
                $"Entry '{entryId}' group membership is sealed by qualification/progression resolution.",
            StageErrorCodes.DuplicateEntry =>
                $"Entry '{entryId}' is already assigned to another group.",
            StageErrorCodes.GroupNotFound => $"Group '{groupId}' was not found.",
            StageErrorCodes.GroupFull =>
                $"Group '{groupId}' already has its PlacesPerGroup entries.",
            _ => $"Manual assignment to group '{groupId}' was refused."
        };

    private string ManualClearRefusalMessage(string code, GroupId groupId, EntryId entryId) =>
        code switch
        {
            StageErrorCodes.StructureLocked =>
                $"Operational structure authoring cannot be modified when status is '{Status}'.",
            StageErrorCodes.GroupNotFound => $"Group '{groupId}' was not found.",
            StageErrorCodes.EntryNotFound =>
                $"Entry '{entryId}' was not found in group '{groupId}'.",
            StageErrorCodes.GroupPlacementResolutionLocked =>
                $"Entry '{entryId}' group membership is sealed by qualification/progression resolution.",
            StageErrorCodes.GroupClearLockedByStageMatches =>
                $"Cannot remove an entry from a group: stage '{Id}' already has an attached match.",
            _ => $"Manual removal from group '{groupId}' was refused."
        };

    private string? FindGroupCapacityRefusal(
        Group group,
        EntryId? entryId,
        int? projectedMemberCount = null)
    {
        if (PlacesPerGroup is not { } capacity || capacity < 1)
        {
            return null;
        }

        if (entryId is { } known && group.Contains(known))
        {
            return null;
        }

        var count = projectedMemberCount ?? group.EntryIds.Count;
        return count >= capacity ? StageErrorCodes.GroupFull : null;
    }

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

    private void EnsureCanAddGroup()
    {
        EnsureNotSwiss("Groups");
        if (_rounds.Count > 0)
        {
            throw new DomainException(
                "Groups cannot be combined with rounds.",
                StageErrorCodes.InvalidComposition);
        }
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

    private void EnsureSwissCompositionAllowed()
    {
        if (_groups.Count > 0 || _rounds.Count > 0 || _slots.Count > 0)
        {
            throw new DomainException(
                "Swiss settings require Matchdays-only composition (no Groups, Rounds, or Slots).",
                StageErrorCodes.InvalidComposition);
        }
    }

    private void EnsureNotSwiss(string composition)
    {
        if (!IsSwiss)
        {
            return;
        }

        throw new DomainException(
            $"{composition} cannot be combined with Swiss settings.",
            StageErrorCodes.InvalidComposition);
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

    private void EnsureSwissByeMutable()
    {
        if (Status is StageStatus.Completed)
        {
            throw new DomainException(
                $"Swiss bye cannot be recorded when status is '{Status}'.",
                StageErrorCodes.InvalidTransition);
        }
    }

    private void RemoveSwissRoundFixture(FixtureId fixtureId, IClock clock)
    {
        EnsureSwissProgressiveMutable();

        var fixture = GetFixture(fixtureId);
        var matchIds = fixture.MatchIds.ToArray();
        ClearMatchPlacements(matchIds);

        if (!_matchdays.Any(matchday => matchday.RemoveFixture(fixtureId)))
        {
            throw new DomainException(
                $"Fixture '{fixtureId}' was not found on a matchday.",
                StageErrorCodes.FixtureNotFound);
        }

        Raise(new StageFixtureRemoved(Id, fixtureId, clock));
    }

    private void RemoveSwissByeForRound(int roundNumber)
    {
        EnsureSwissProgressiveMutable();
        var index = _swissByeHistory.FindIndex(bye => bye.RoundIndex == roundNumber);
        if (index >= 0)
        {
            _swissByeHistory.RemoveAt(index);
        }
    }

    /// <summary>
    /// Swiss progressive round materialization: Draft/Ready/Running, not Suspended/Completed.
    /// Does not call <see cref="EnsureStructureMutable"/> (StructureLocked stays for non-Swiss ops).
    /// </summary>
    private void EnsureSwissProgressiveMutable()
    {
        if (!IsSwiss)
        {
            throw new DomainException(
                "Swiss progressive round APIs require Swiss settings.",
                StageErrorCodes.SwissSettingsInvalid);
        }

        if (Status is StageStatus.Suspended or StageStatus.Completed)
        {
            throw new DomainException(
                $"Swiss round cannot be materialized when status is '{Status}'.",
                StageErrorCodes.InvalidTransition);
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

    private bool IsSlotReferencedByBracketPair(string slotKey) =>
        _bracketPairs.Any(p =>
            string.Equals(p.SlotAKey, slotKey, StringComparison.Ordinal)
            || string.Equals(p.SlotBKey, slotKey, StringComparison.Ordinal));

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

    private void EnsureBracketPairSlotExists(string slotKey)
    {
        if (FindSlot(slotKey) is null)
        {
            throw new DomainException(
                $"Slot '{slotKey}' was not found.",
                StageErrorCodes.SlotNotFound);
        }
    }

    /// <summary>
    /// Ensures Fixture ↔ BracketPair binding when pairs are defined on the stage.
    /// </summary>
    private void EnsureFixtureBracketPairBinding(string? slotAKey, string? slotBKey, string? bracketPairKey)
    {
        if (string.IsNullOrWhiteSpace(bracketPairKey))
        {
            if (_bracketPairs.Count > 0)
            {
                throw new DomainException(
                    "A BracketPair key is required when the stage defines BracketPairs.",
                    StageErrorCodes.InvalidConfiguration);
            }

            return;
        }

        var pair = FindBracketPair(bracketPairKey)
                   ?? throw new DomainException(
                       $"BracketPair '{BracketPair.NormalizePairKey(bracketPairKey)}' was not found.",
                       StageErrorCodes.InvalidConfiguration);

        if (!pair.MatchesSlots(slotAKey, slotBKey))
        {
            throw new DomainException(
                $"Fixture slots do not match BracketPair '{pair.PairKey}' ({pair.SlotAKey}/{pair.SlotBKey}).",
                StageErrorCodes.InvalidConfiguration);
        }

        if (FindFixtureByBracketPairKey(pair.PairKey) is not null)
        {
            throw new DomainException(
                $"BracketPair '{pair.PairKey}' already has a Fixture.",
                StageErrorCodes.InvalidConfiguration);
        }
    }

    /// <summary>
    /// Rejects removing any BracketPair still referenced by a Fixture.
    /// </summary>
    private void EnsureNoReferencedBracketPairRemoved(HashSet<string> remainingPairKeys)
    {
        foreach (var fixture in EnumerateFixtures())
        {
            if (fixture.BracketPairKey is null)
            {
                continue;
            }

            if (!remainingPairKeys.Contains(fixture.BracketPairKey))
            {
                throw new DomainException(
                    $"Cannot remove BracketPair '{fixture.BracketPairKey}' while Fixture '{fixture.Id}' references it.",
                    StageErrorCodes.InvalidConfiguration);
            }
        }
    }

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
            var entryPairs = _bracketPairs
                .Where(pair => !pair.IsThirdPlace && pair.RoundNumber == 1)
                .ToArray();
            if (entryPairs.Length == 0
                || entryPairs.Any(pair => !IsSlotPlayableForStart(pair.SlotAKey)
                                          || !IsSlotPlayableForStart(pair.SlotBKey)))
            {
                throw new DomainException(
                    "Cup entry-round places must all be filled before Start.",
                    StageErrorCodes.NotReady);
            }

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

    private bool IsSlotPlayableForStart(string slotKey) => FindSlot(slotKey)?.EntryId is not null;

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

    private Round? ResolveRoundForCupConfrontation(BracketPair pair) =>
        CupShape is null
            ? null
            : CupBracketRoundMapping.ResolveRoundOwningPair(_rounds, CupShape, _bracketPairs, pair);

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

    private void EnsureNoAttachedMatchesForCupShapeEdit()
    {
        if (EnumerateFixtures().Any(fixture => fixture.MatchIds.Count > 0))
        {
            throw new DomainException(
                "Cup tree shape cannot change while matches exist on the stage.",
                StageErrorCodes.StructureLocked);
        }
    }
}
