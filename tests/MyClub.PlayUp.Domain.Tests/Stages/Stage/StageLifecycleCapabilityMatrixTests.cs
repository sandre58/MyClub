// -----------------------------------------------------------------------
// <copyright file="StageLifecycleCapabilityMatrixTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

/// <summary>
/// Status × topology matrix for <see cref="StageCapabilities"/> and the seven lifecycle transitions.
/// </summary>
public sealed class StageLifecycleCapabilityMatrixTests
{
    public static TheoryData<Topology, StageStatus> Cells { get; } = BuildCells();

    public static TheoryData<Topology, StageStatus, StageTransition> CellsAndTransitions { get; } =
        BuildCellsAndTransitions();

    private static TheoryData<Topology, StageStatus> BuildCells()
    {
        var data = new TheoryData<Topology, StageStatus>();
        foreach (var topology in Enum.GetValues<Topology>())
        {
            foreach (var status in Enum.GetValues<StageStatus>())
            {
                data.Add(topology, status);
            }
        }

        return data;
    }

    private static TheoryData<Topology, StageStatus, StageTransition> BuildCellsAndTransitions()
    {
        var data = new TheoryData<Topology, StageStatus, StageTransition>();
        foreach (var topology in Enum.GetValues<Topology>())
        {
            foreach (var status in Enum.GetValues<StageStatus>())
            {
                foreach (var transition in Enum.GetValues<StageTransition>())
                {
                    data.Add(topology, status, transition);
                }
            }
        }

        return data;
    }

    private static bool TransitionAllowed(StageStatus status, StageTransition transition) => transition switch
    {
        StageTransition.Prepare => status == StageStatus.Draft,
        StageTransition.Start => status == StageStatus.Ready,
        StageTransition.Suspend => status == StageStatus.Running,
        StageTransition.Resume => status == StageStatus.Suspended,
        StageTransition.Complete => status is StageStatus.Running or StageStatus.Suspended,
        StageTransition.RevertToDraft => status == StageStatus.Ready,
        StageTransition.RevertToReady => status is StageStatus.Running or StageStatus.Suspended,
        _ => throw new ArgumentOutOfRangeException(nameof(transition), transition, null)
    };

    private static StageStatus TransitionTarget(StageTransition transition) => transition switch
    {
        StageTransition.Prepare => StageStatus.Ready,
        StageTransition.Start or StageTransition.Resume => StageStatus.Running,
        StageTransition.Suspend => StageStatus.Suspended,
        StageTransition.Complete => StageStatus.Completed,
        StageTransition.RevertToDraft => StageStatus.Draft,
        StageTransition.RevertToReady => StageStatus.Ready,
        _ => throw new ArgumentOutOfRangeException(nameof(transition), transition, null)
    };

    private static string TransitionRefusal(StageTransition transition) => transition switch
    {
        StageTransition.Complete => StageErrorCodes.CompletionNotAllowed,
        StageTransition.RevertToReady => StageErrorCodes.RevertToReadyNotAllowed,
        _ => StageErrorCodes.InvalidTransition
    };

    private static void Expect(string operation, Action act, string? refusalCode)
    {
        if (refusalCode is null)
        {
            act.Should().NotThrow(operation);
            return;
        }

        act.Should().Throw<DomainException>(operation).Which.Code.Should().Be(refusalCode, operation);
    }

    private static ResolutionProvenance QualificationProvenance(Stage source) =>
        new(ResolutionProvenanceKind.Qualification, $"Q|{source.Id.Value:N}|applied", "fp");

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [MemberData(nameof(Cells))]
    public void Capabilities_follow_status_and_topology(Topology topology, StageStatus status)
    {
        var stage = Build(topology, status).Stage;
        var progressive = topology is Topology.MultiRoundCup or Topology.Swiss;
        var swiss = topology == Topology.Swiss;

        var caps = stage.Capabilities;
        caps.Status.Should().Be(status);
        caps.IsProgressiveTopology.Should().Be(progressive);
        caps.IsSwiss.Should().Be(swiss);
        (stage.CupShape is not null || stage.IsSwiss).Should().Be(progressive);
        caps.CanEditStructure.Should().Be(status == StageStatus.Draft);
        caps.CanEditOperationalAuthoring.Should().Be(status is StageStatus.Draft or StageStatus.Ready);
        caps.CanEditQualificationAfterApply.Should().Be(status != StageStatus.Completed);
        caps.CanProduceMatches.Should().Be(
            status is StageStatus.Draft or StageStatus.Ready
            || (status == StageStatus.Running && progressive));
        caps.CanRemoveMatchProduction.Should().Be(status is StageStatus.Draft or StageStatus.Ready);
        caps.CanEditStandingRules.Should().Be(
            status is StageStatus.Draft or StageStatus.Running or StageStatus.Suspended);
        caps.CanEditResolution.Should().Be(status != StageStatus.Completed);
        caps.CanRenameDisplayName.Should().Be(status != StageStatus.Completed);
        stage.CanRenameDisplayName().Should().Be(caps.CanRenameDisplayName);
        caps.CanEditPenalties.Should().Be(status != StageStatus.Completed);
        caps.CanRecordSwissBye.Should().Be(swiss && status != StageStatus.Completed);
        caps.CanMaterializeSwissRound.Should().Be(
            swiss && status is StageStatus.Draft or StageStatus.Ready or StageStatus.Running);

        foreach (var transition in Enum.GetValues<StageTransition>())
        {
            var allowed = TransitionAllowed(status, transition);
            caps.CanTransition(transition).Should().Be(allowed);
            StageLifecycleTransitions.IsAllowed(status, transition).Should().Be(allowed);
            StageLifecycleTransitions.TargetStatus(transition).Should().Be(TransitionTarget(transition));
            StageLifecycleTransitions.RefusalCode(transition).Should().Be(TransitionRefusal(transition));
        }

        if (topology != Topology.ChampionshipOrGroups)
        {
            return;
        }

        var championship = BuildChampionship(status).Stage.Capabilities;
        championship.Should().Be(caps);
    }

    [Theory]
    [MemberData(nameof(CellsAndTransitions))]
    public void Lifecycle_transitions_follow_the_table(
        Topology topology,
        StageStatus status,
        StageTransition transition)
    {
        var stage = Build(topology, status).Stage;
        var act = () => Apply(stage, transition);
        if (!TransitionAllowed(status, transition))
        {
            act.Should().Throw<DomainException>().Which.Code.Should().Be(TransitionRefusal(transition));
            stage.Status.Should().Be(status);
            return;
        }

        act.Should().NotThrow();
        stage.Status.Should().Be(TransitionTarget(transition));
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void Operations_follow_capabilities(Topology topology, StageStatus status)
    {
        var caps = Build(topology, status).Stage.Capabilities;

        var structure = Build(topology, status);
        Expect(
            "structure-same-stage",
            () => structure.Stage.ReplaceMatchRules(structure.Stage.Regulation.MatchRules, _clock),
            caps.CanEditStructure ? null : StageErrorCodes.StructureLocked);

        var authoring = Build(topology, status).Stage;
        Expect(
            "operational-authoring",
            () => StageDrawService.CreateDraw(authoring, new StageDraws(authoring.Id), DrawResolutionKind.Slot, _clock),
            caps.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked);

        Expect(
            "qualification-without-apply-witness",
            () => Build(topology, status).Stage.ReplaceQualificationRules(null, _clock),
            caps.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked);

        var withWitness = Build(topology, status);
        var appliedWitness = AppliedWitness(withWitness.Stage);
        Expect(
            "qualification-with-apply-witness",
            () => withWitness.Stage.ReplaceQualificationRules(null, _clock, appliedWitness),
            caps.CanEditQualificationAfterApply ? null : StageErrorCodes.StructureLocked);

        var unverifiedWitness = Build(topology, status);
        var emptyWitness = QualificationResolutionApplyWitness.Verify(
            unverifiedWitness.Stage,
            [unverifiedWitness.Stage]);
        Expect(
            "qualification-with-witness-without-apply",
            () => unverifiedWitness.Stage.ReplaceQualificationRules(null, _clock, emptyWitness),
            caps.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked);

        Expect(
            "progression-rules",
            () =>
            {
                var specimen = Build(topology, status);
                CompetitionStructureFixture.ReplaceProgressionRules(specimen.Stage, null, _clock, [specimen.Stage]);
            },
            caps.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked);

        Expect(
            "final-ranking-rules",
            () => Build(topology, status).Stage.ReplaceFinalRankingRules(null, _clock),
            caps.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked);

        Expect(
            "affectation-authoring",
            () => Build(topology, status).Stage.ReplaceManualEntries([], _clock),
            caps.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked);

        AssertMatchProduction(topology, status, caps);
        AssertStandingRules(topology, status, caps);
        AssertTieFormat(topology, status);
        AssertRenamePenaltiesResolution(topology, status, caps);
        AssertDrawProjection(topology, status, caps);
        AssertSwiss(topology, status, caps);
        AssertCupGuards(topology, status, caps);
    }

    private void AssertMatchProduction(Topology topology, StageStatus status, StageCapabilities caps)
    {
        var add = Build(topology, status);
        var fixturesBefore = add.Stage.Matchdays.SelectMany(matchday => matchday.Fixtures)
            .Concat(add.Stage.Rounds.SelectMany(round => round.Fixtures))
            .Count();
        var productionRefusal = topology == Topology.Swiss
            ? StageErrorCodes.SwissRoundLocked
            : StageErrorCodes.StructureLocked;
        Expect(
            "match-production-add",
            () => AddProductionFixture(add),
            caps.CanProduceMatches ? null : productionRefusal);
        var fixturesAfter = add.Stage.Matchdays.SelectMany(matchday => matchday.Fixtures)
            .Concat(add.Stage.Rounds.SelectMany(round => round.Fixtures))
            .Count();
        fixturesAfter.Should().Be(caps.CanProduceMatches ? fixturesBefore + 1 : fixturesBefore);

        var remove = Build(topology, status);
        var removeBefore = remove.Stage.Matchdays.SelectMany(matchday => matchday.Fixtures)
            .Concat(remove.Stage.Rounds.SelectMany(round => round.Fixtures))
            .Count();
        Expect(
            "match-production-remove",
            () => remove.Stage.RemoveFixture(remove.FixtureId, _clock),
            caps.CanRemoveMatchProduction ? null : productionRefusal);
        var removeAfter = remove.Stage.Matchdays.SelectMany(matchday => matchday.Fixtures)
            .Concat(remove.Stage.Rounds.SelectMany(round => round.Fixtures))
            .Count();
        removeAfter.Should().Be(caps.CanRemoveMatchProduction ? removeBefore - 1 : removeBefore);

        var attach = Build(topology, status);
        Expect(
            "match-production-attach",
            () => attach.Stage.AttachMatch(attach.FixtureId, MatchId.New(), 1, _clock),
            caps.CanProduceMatches ? null : productionRefusal);

        var detach = Build(topology, status);
        var attachedMatchId = MatchId.New();
        if (caps.CanProduceMatches)
        {
            detach.Stage.AttachMatch(detach.FixtureId, attachedMatchId, 1, _clock);
        }

        Expect(
            "match-production-detach",
            () => detach.Stage.DetachMatch(detach.FixtureId, attachedMatchId, _clock),
            caps.CanRemoveMatchProduction ? null : productionRefusal);

        if (topology is Topology.ChampionshipOrGroups or Topology.Swiss)
        {
            var addMatchday = Build(topology, status);
            var nextNumber = addMatchday.Stage.Matchdays.Max(matchday => matchday.Number) + 1;
            var roundCount = addMatchday.Stage.SwissSettings?.RoundCount ?? int.MaxValue;
            var addMatchdayRefusal = !caps.CanProduceMatches
                ? productionRefusal
                : nextNumber <= roundCount
                    ? null
                    : StageErrorCodes.SwissSettingsInvalid;
            Expect(
                "match-production-add-matchday",
                () => addMatchday.Stage.AddMatchday(nextNumber, _clock),
                addMatchdayRefusal);

            var removeMatchday = Build(topology, status);
            Expect(
                "match-production-remove-matchday",
                () => removeMatchday.Stage.RemoveMatchday(removeMatchday.MatchdayId!.Value, _clock),
                caps.CanRemoveMatchProduction ? null : productionRefusal);
        }

        if (topology != Topology.Swiss)
        {
            return;
        }

        var swissAdd = Build(topology, status);
        var matchdaysBefore = swissAdd.Stage.Matchdays.Count;
        var nextSwissRound = matchdaysBefore == 0
            ? 1
            : swissAdd.Stage.Matchdays.Max(matchday => matchday.Number) + 1;
        Expect(
            "swiss-round-add",
            () => swissAdd.Stage.AddMatchday(nextSwissRound, _clock),
            caps.CanMaterializeSwissRound ? null : StageErrorCodes.SwissRoundLocked);
        swissAdd.Stage.Matchdays.Should().HaveCount(
            caps.CanMaterializeSwissRound ? matchdaysBefore + 1 : matchdaysBefore);

        var swissRemove = Build(topology, status);
        Expect(
            "swiss-round-remove",
            () => swissRemove.Stage.RemoveSwissRoundMaterialization(swissRemove.Stage.Matchdays[0].Number, _clock),
            caps.CanMaterializeSwissRound ? null : StageErrorCodes.SwissRoundLocked);
        swissRemove.Stage.Matchdays.Should().HaveCount(caps.CanMaterializeSwissRound ? 0 : 1);
    }

    private void AssertStandingRules(Topology topology, StageStatus status, StageCapabilities caps)
    {
        var specimen = Build(topology, status);
        var classifying = specimen.Stage.Regulation.StandingRules is not null;
        var standingRefusal = !caps.CanEditStandingRules
            ? StageErrorCodes.StandingRulesLocked
            : classifying
                ? null
                : StageErrorCodes.StandingRulesInvariant;
        Expect(
            "standing-rules",
            () => specimen.Stage.ReplaceStandingRules(
                new StandingRules(new PointsPolicy(2, 1, 0), [RankingCriterion.Points]),
                _clock),
            standingRefusal);

        if (caps.CanEditStandingRules && classifying)
        {
            specimen.Stage.Regulation.StandingRules!.Points.WinPoints.Should().Be(2);
        }
    }

    private void AssertTieFormat(Topology topology, StageStatus status)
    {
        var unchanged = Build(topology, status);
        Expect(
            "tie-format-unchanged",
            () => unchanged.Stage.ReplaceDefaultTieFormat(unchanged.Stage.Regulation.TieFormat, _clock),
            status is StageStatus.Draft or StageStatus.Ready ? null : StageErrorCodes.StructureLocked);
        unchanged.Stage.Regulation.TieFormat.Should().BeNull();

        var mutated = Build(topology, status);
        Expect(
            "tie-format-mutation",
            () => mutated.Stage.ReplaceDefaultTieFormat(new TieFormat(TieFormat.TwoLegs, aggregateScoring: true), _clock),
            status == StageStatus.Draft ? null : StageErrorCodes.StructureLocked);
    }

    private void AssertRenamePenaltiesResolution(Topology topology, StageStatus status, StageCapabilities caps)
    {
        Expect(
            "rename",
            () => Build(topology, status).Stage.Rename(new StageName("Renamed")),
            caps.CanRenameDisplayName ? null : StageErrorCodes.DisplayNameLocked);
        Expect(
            "penalties",
            () =>
            {
                var built = Build(topology, status);
                new StageStandingPenalties(built.Stage.Id).AddPenalty(built.Stage.Capabilities, EntryId.New(), 1, _clock);
            },
            caps.CanEditPenalties ? null : StageErrorCodes.PenaltiesLocked);
        Expect(
            "resolution",
            () => Build(topology, status).Stage.AddResolvedPopulationEntry(EntryId.New(), _clock, ResolutionProvenance.Unverified()),
            caps.CanEditResolution ? null : StageErrorCodes.ResolutionLocked);
    }

    private void AssertDrawProjection(Topology topology, StageStatus status, StageCapabilities caps)
    {
        var specimen = Build(topology, status);
        var refusal = specimen.Stage.FindManualPlacementLifecycleRefusal();
        if (caps.CanEditOperationalAuthoring)
        {
            refusal.Should().BeNull();
        }
        else
        {
            refusal.Should().Be(StageErrorCodes.StructureLocked);
        }

        if (specimen.GroupId is not { } groupId)
        {
            return;
        }

        Expect(
            "group-capacity",
            () => specimen.Stage.SetGroupCapacity(groupId, 3, 0),
            caps.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked);
        if (caps.CanEditOperationalAuthoring)
        {
            specimen.Stage.GetGroup(groupId).Capacity.Should().Be(3);
        }
    }

    private void AssertSwiss(Topology topology, StageStatus status, StageCapabilities caps)
    {
        var bye = Build(topology, status);
        var byeRefusal = topology == Topology.Swiss
            ? caps.CanRecordSwissBye ? null : StageErrorCodes.SwissByeLocked
            : status == StageStatus.Completed
                ? StageErrorCodes.SwissByeLocked
                : StageErrorCodes.SwissByeInvalid;
        Expect("swiss-bye", () => bye.Stage.RecordSwissBye(1, EntryId.New()), byeRefusal);

        if (topology == Topology.Swiss)
        {
            return;
        }

        Expect(
            "swiss-production-on-other-topology",
            () => Build(topology, status).Stage.RemoveSwissRoundMaterialization(1, _clock),
            StageErrorCodes.SwissSettingsInvalid);
        Expect(
            "swiss-install-on-other-topology",
            () => Build(topology, status).Stage.InstallSwissEntryRound(2, null, null),
            StageErrorCodes.SwissSettingsInvalid);
    }

    private void AssertCupGuards(Topology topology, StageStatus status, StageCapabilities caps)
    {
        var clear = Build(topology, status);
        var hadShape = clear.Stage.HasCupShape;
        Expect(
            "clear-cup-shape",
            clear.Stage.ClearCupShape,
            caps.CanEditStructure ? null : StageErrorCodes.StructureLocked);
        clear.Stage.HasCupShape.Should().Be(!caps.CanEditStructure && hadShape);

        Expect(
            "append-bracket-pair",
            () => Build(topology, status).Stage.AppendCanonicalBracketPairs(
                [new BracketPair("PX", "NO-A", "NO-B")]),
            caps.CanEditOperationalAuthoring ? StageErrorCodes.SlotNotFound : StageErrorCodes.StructureLocked);

        if (topology != Topology.Swiss)
        {
            return;
        }

        var install = Build(topology, status);
        Expect(
            "install-swiss-entry-round",
            () => install.Stage.InstallSwissEntryRound(2, null, null),
            caps.CanEditOperationalAuthoring ? null : StageErrorCodes.StructureLocked);
        if (!caps.CanEditOperationalAuthoring) return;
        install.Stage.SwissSettings!.TeamCount.Should().Be(2);
        install.Stage.Status.Should().Be(status);
    }

    private QualificationResolutionApplyWitness AppliedWitness(Stage source)
    {
        var destination = Stage.Create(
            source.CompetitionId,
            new StageName("Applied destination"),
            SampleRegulations.Standard(),
            _clock);
        destination.AddSlot("S1");
        destination.ApplyResolvedEntry(
            "S1",
            EntryId.New(),
            _clock,
            QualificationProvenance(source));
        return QualificationResolutionApplyWitness.Verify(source, [source, destination]);
    }

    private void AddProductionFixture(Specimen specimen)
    {
        if (specimen.RoundId is not { } roundId)
        {
            specimen.Stage.AddFixture(specimen.MatchdayId!.Value, _clock);
            return;
        }

        var pair = specimen.Stage.BracketPairs.First(item =>
            specimen.Stage.FindFixtureByBracketPairKey(item.PairKey) is null
            && (specimen.Stage.CupShape is null || item.RoundNumber == 1));
        specimen.Stage.AddFixture(
            roundId,
            _clock,
            pair.SlotAKey,
            pair.SlotBKey,
            pair.PairKey);
    }

    private void Apply(Stage stage, StageTransition transition)
    {
        switch (transition)
        {
            case StageTransition.Prepare:
                stage.Prepare(_clock);
                break;
            case StageTransition.Start:
                stage.Start(_clock, []);
                break;
            case StageTransition.Suspend:
                stage.Suspend(_clock);
                break;
            case StageTransition.Resume:
                stage.Resume(_clock);
                break;
            case StageTransition.Complete:
                stage.Complete(_clock);
                break;
            case StageTransition.RevertToDraft:
                stage.RevertToDraft(SampleRegulations.Standard(), _clock);
                break;
            case StageTransition.RevertToReady:
                stage.RevertToReady(_clock);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(transition), transition, null);
        }
    }

    private Specimen Build(Topology topology, StageStatus status) => topology switch
    {
        Topology.ChampionshipOrGroups => Advance(BuildGroups(), status),
        Topology.OneRoundCup => Advance(BuildOneRoundCup(), status),
        Topology.MultiRoundCup => Advance(BuildMultiRoundCup(), status),
        Topology.Swiss => Advance(BuildSwiss(), status),
        _ => throw new ArgumentOutOfRangeException(nameof(topology), topology, null)
    };

    private Specimen BuildChampionship(StageStatus status)
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("League"), SampleRegulations.Standard(), _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var fixture = stage.AddFixture(matchday.Id, _clock);
        return Advance(new Specimen(stage, fixture.Id, matchday.Id, null, null), status);
    }

    private Specimen BuildGroups()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var group = stage.AddGroup("A", _clock);
        var matchday = stage.AddMatchday(1, _clock);
        var fixture = stage.AddFixture(matchday.Id, _clock);
        return new Specimen(stage, fixture.Id, matchday.Id, null, group.Id);
    }

    private Specimen BuildOneRoundCup()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("Round", _clock);
        for (var index = 1; index <= 4; index++)
        {
            stage.AddSlot($"S{index}");
        }

        stage.SeedEntryRoundBracketPairs();
        foreach (var slot in stage.Slots)
        {
            stage.ApplyResolvedEntry(slot.SlotKey, EntryId.New(), _clock, ResolutionProvenance.Unverified());
        }

        var pair = stage.BracketPairs[0];
        var fixture = stage.AddFixture(round.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        return new Specimen(stage, fixture.Id, null, round.Id, null);
    }

    private Specimen BuildMultiRoundCup()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup tree"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(2, 2, false), _clock, [stage]);
        foreach (var slot in stage.Slots)
        {
            stage.ApplyResolvedEntry(slot.SlotKey, EntryId.New(), _clock, ResolutionProvenance.Unverified());
        }

        var round = stage.Rounds.Single(item => item.CupTreeRoundNumber == 1);
        var pair = stage.BracketPairs.First(item => item.RoundNumber == 1);
        var fixture = stage.AddFixture(round.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        return new Specimen(stage, fixture.Id, null, round.Id, null);
    }

    private Specimen BuildSwiss()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3));
        var matchday = stage.AddMatchday(1, _clock);
        var fixture = stage.AddFixture(matchday.Id, _clock);
        return new Specimen(stage, fixture.Id, matchday.Id, null, null);
    }

    private Specimen Advance(Specimen specimen, StageStatus status)
    {
        var stage = specimen.Stage;
        if (status == StageStatus.Draft)
        {
            return specimen;
        }

        stage.Prepare(_clock);
        if (status == StageStatus.Ready)
        {
            return specimen;
        }

        stage.Start(_clock, []);
        switch (status)
        {
            case StageStatus.Running:
                return specimen;
            case StageStatus.Suspended:
                stage.Suspend(_clock);
                return specimen;
            default:
                stage.Complete(_clock);
                return specimen;
        }
    }

    private sealed record Specimen(
        Stage Stage,
        FixtureId FixtureId,
        MatchdayId? MatchdayId,
        RoundId? RoundId,
        GroupId? GroupId);

    /// <summary>Topology axis of the matrix. Championship and Groups share one capability profile.</summary>
    public enum Topology
    {
        /// <summary>Groups with a matchday. Same capabilities as a championship.</summary>
        ChampionshipOrGroups,

        /// <summary>One knockout round and no persisted cup shape.</summary>
        OneRoundCup,

        /// <summary>Persisted multi-round cup tree.</summary>
        MultiRoundCup,

        /// <summary>Swiss settings, no cup shape.</summary>
        Swiss
    }
}
