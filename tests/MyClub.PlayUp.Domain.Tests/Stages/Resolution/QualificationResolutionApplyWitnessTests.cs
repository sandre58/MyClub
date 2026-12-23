// -----------------------------------------------------------------------
// <copyright file="QualificationResolutionApplyWitnessTests.cs" company="Stéphane ANDRE">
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
/// Domain proof of a qualification Apply, and the lifecycle gate that consumes it.
/// </summary>
public sealed class QualificationResolutionApplyWitnessTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero));

    public static TheoryData<StageStatus> Statuses { get; } =
    [
        StageStatus.Draft,
        StageStatus.Ready,
        StageStatus.Running,
        StageStatus.Suspended,
        StageStatus.Completed
    ];

    private static ResolutionProvenance Provenance(Stage source) =>
        new(ResolutionProvenanceKind.Qualification, $"Q|{source.Id.Value:N}|applied", "fp");

    private static QualificationRules Replacement(Stage destination) =>
        new(
        [
            new QualificationPath(
                1,
                QualificationSource.Overall(),
                new QualificationSelection(SelectionMode.Position, 1),
                PathDestination.ForSlot(destination.Id, "S1"))
        ]);

    [Theory]
    [MemberData(nameof(Statuses))]
    public void ReplaceQualificationRules_without_witness_follows_operational_authoring(StageStatus status)
    {
        var stage = Advance(CreateSource(), status);
        var act = () => stage.ReplaceQualificationRules(null, _clock);

        if (status is StageStatus.Draft or StageStatus.Ready)
        {
            act.Should().NotThrow();
            return;
        }

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
    }

    [Theory]
    [MemberData(nameof(Statuses))]
    public void ReplaceQualificationRules_with_verified_witness_follows_after_apply(StageStatus status)
    {
        var stage = CreateSource();
        var destination = CreateDestination(stage);
        ApplySlotQualification(stage, destination);
        Advance(stage, status);
        var witness = QualificationResolutionApplyWitness.Verify(stage, [stage, destination]);
        witness.HasAppliedResolution.Should().BeTrue();

        var act = () => stage.ReplaceQualificationRules(Replacement(destination), _clock, witness);

        if (status is StageStatus.Completed)
        {
            act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
            return;
        }

        act.Should().NotThrow();
        stage.Regulation.QualificationRules.Should().NotBeNull();
    }

    [Theory]
    [InlineData(StageStatus.Running)]
    [InlineData(StageStatus.Suspended)]
    public void Witness_without_applied_resolution_cannot_unlock_running_or_suspended(StageStatus status)
    {
        var stage = Advance(CreateSource(), status);
        var witness = QualificationResolutionApplyWitness.Verify(stage, [stage]);
        witness.HasAppliedResolution.Should().BeFalse();

        var act = () => stage.ReplaceQualificationRules(null, _clock, witness);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
    }

    [Fact]
    public void Witness_for_another_stage_cannot_unlock_this_stage()
    {
        var stage = Advance(CreateSource(), StageStatus.Running);
        var other = CreateSource();
        var destination = CreateDestination(other);
        ApplySlotQualification(other, destination);
        var foreignWitness = QualificationResolutionApplyWitness.Verify(other, [other, destination]);

        var act = () => stage.ReplaceQualificationRules(null, _clock, foreignWitness);

        act.Should().Throw<ArgumentException>().WithParameterName("applyWitness");
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Verify_detects_qualification_provenance_on_a_slot()
    {
        var source = CreateSource();
        var destination = CreateDestination(source);
        ApplySlotQualification(source, destination);

        QualificationResolutionApplyWitness.Verify(source, [source, destination])
            .HasAppliedResolution.Should().BeTrue();
        QualificationResolutionApplyWitness.Verify(source, [source])
            .HasAppliedResolution.Should().BeFalse();
    }

    [Fact]
    public void Verify_detects_qualification_provenance_on_a_composition_entry()
    {
        var source = CreateSource();
        var destination = CreateSource();
        destination.AddResolvedPopulationEntry(EntryId.New(), _clock, Provenance(source));

        QualificationResolutionApplyWitness.Verify(source, [source, destination])
            .HasAppliedResolution.Should().BeTrue();
    }

    [Fact]
    public void Verify_detects_qualification_provenance_on_a_group_row()
    {
        var source = CreateSource();
        var destination = Stage.Create(
            CompetitionId.New(),
            new StageName("Groups"),
            SampleRegulations.Standard(),
            _clock);
        var group = destination.AddGroup("A", _clock);
        var entry = EntryId.New();
        destination.ReplaceManualEntries([entry], _clock);
        destination.AssignEntryToGroup(group.Id, entry);
        destination.WriteGroupResolutionProvenance(group.Id, entry, Provenance(source));

        QualificationResolutionApplyWitness.Verify(source, [source, destination])
            .HasAppliedResolution.Should().BeTrue();
    }

    [Fact]
    public void Progression_provenance_does_not_prove_a_qualification_apply()
    {
        var source = CreateSource();
        var destination = CreateDestination(source);
        destination.ApplyResolvedEntry(
            "S1",
            EntryId.New(),
            _clock,
            new ResolutionProvenance(ResolutionProvenanceKind.Progression, $"P|{source.Id.Value:N}|applied", "fp"));

        QualificationResolutionApplyWitness.Verify(source, [source, destination])
            .HasAppliedResolution.Should().BeFalse();
    }

    private Stage CreateSource()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("League"), SampleRegulations.Standard(), _clock);
        stage.AddMatchday(1, _clock);
        return stage;
    }

    private Stage CreateDestination(Stage source)
    {
        var destination = Stage.Create(
            source.CompetitionId,
            new StageName("Terminal"),
            SampleRegulations.Standard(),
            _clock);
        destination.AddMatchday(1, _clock);
        destination.AddSlot("S1");
        return destination;
    }

    private void ApplySlotQualification(Stage source, Stage destination) =>
        destination.ApplyResolvedEntry("S1", EntryId.New(), _clock, Provenance(source));

    private Stage Advance(Stage stage, StageStatus status)
    {
        if (status == StageStatus.Draft)
        {
            return stage;
        }

        stage.Prepare(_clock);
        if (status == StageStatus.Ready)
        {
            return stage;
        }

        stage.Start(_clock, []);
        switch (status)
        {
            case StageStatus.Running:
                return stage;
            case StageStatus.Suspended:
                stage.Suspend(_clock);
                return stage;
            default:
                stage.Complete(_clock);
                return stage;
        }
    }
}
