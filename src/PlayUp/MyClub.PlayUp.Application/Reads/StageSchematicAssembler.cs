// -----------------------------------------------------------------------
// <copyright file="StageSchematicAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Assembles <see cref="StageSchematicDto"/> — form units + placed entries (no Composition k projection).
/// </summary>
public static class StageSchematicAssembler
{
    public const string FormKindCupSlot = "CupSlot";

    /// <summary>Round name on the Swiss orphan case when the team count is odd.</summary>
    public const string SwissExemptRoundName = "Exempt";
    public const string FormKindGroupPlace = "GroupPlace";
    public const string FormKindRosterPlace = "RosterPlace";

    /// <summary>Groups seat that a manual assign or clear may change.</summary>
    public const string GroupSeatEditable = GroupSeatModes.Editable;

    /// <summary>Groups seat occupied by a qualification or progression resolution.</summary>
    public const string GroupSeatQualProg = GroupSeatModes.QualProg;

    /// <summary>Groups seat occupied by an applied group draw.</summary>
    public const string GroupSeatDraw = GroupSeatModes.Draw;

    /// <summary>Empty Groups seat whose target group already has an attached match.</summary>
    public const string GroupSeatMatchLocked = GroupSeatModes.MatchLocked;

    /// <summary>Empty Groups seat held for an unresolved qualification or progression feed.</summary>
    public const string GroupSeatReserved = GroupSeatModes.Reserved;

    /// <summary>Groups seat blocked because a group draw is still in progress, including a draft.</summary>
    public const string GroupSeatDrawPending = GroupSeatModes.DrawPending;

    /// <summary>
    /// Maps stage form + placement into the schematic read model.
    /// </summary>
    /// <param name="stage">Target stage (full structure).</param>
    /// <param name="competition">Owning competition (entry presentation).</param>
    /// <param name="competitionStages">All competition stages (inbound WhoFeeds).</param>
    /// <param name="matchRows">Stage match rows (pairing-draw cup sides); empty when unavailable.</param>
    /// <param name="matchSummariesByStage">Upstream fixture rows for Qual/Prog seat projection on cup slots.</param>
    /// <param name="championshipSwissExpectedOccupancy">
    /// Expected occupancy for Championship / Swiss Places N when set.
    /// Non-positive values leave Places N unknown.
    /// Null reads the configured expected occupancy. Ignored for other formats.
    /// </param>
    /// <param name="includeGroupSeatModes">
    /// When <see langword="false"/>, Groups cases omit seat mode, clear, excess, and outside-composition.
    /// Occupancy counts use that path and must not evaluate placement guards.
    /// </param>
    /// <returns>The assembled schematic.</returns>
    public static StageSchematicDto Assemble(
        Stage stage,
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<MatchSummaryRow>? matchRows = null,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage = null,
        int? championshipSwissExpectedOccupancy = null,
        bool includeGroupSeatModes = true)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var format = StructureSkeleton.InferFormat(stage);
        var entries = EntryDisplayNames.ToEntries(competition);

        return format switch
        {
            StructureFormatKind.Cup => AssembleCup(
                stage,
                competitionStages,
                entries,
                matchRows ?? [],
                matchSummariesByStage),
            StructureFormatKind.Groups => AssembleGroups(
                stage,
                competitionStages,
                entries,
                matchRows ?? [],
                includeGroupSeatModes),
            StructureFormatKind.Swiss when stage.Slots.Count > 0 => AssembleSwiss(
                stage,
                competitionStages,
                entries),
            StructureFormatKind.Championship or StructureFormatKind.Swiss =>
                AssembleRosterCapacity(
                    stage,
                    competition,
                    competitionStages,
                    format.Value,
                    entries,
                    championshipSwissExpectedOccupancy),
            _ => Empty(stage, format)
        };
    }

    private static StageSchematicDto Empty(Stage stage, StructureFormatKind? format) =>
        new(
            stage.Id.Value,
            stage.CompetitionId.Value,
            stage.Name.Value,
            stage.Status,
            format,
            [],
            [],
            SwissRoundCount: stage.SwissSettings?.RoundCount,
            CupRoundCount: format == StructureFormatKind.Cup ? stage.Rounds.Count : null);

    private static StageSchematicDto AssembleCup(
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries,
        IReadOnlyList<MatchSummaryRow> matchRows,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage)
    {
        _ = matchRows;
        var feedBySlot = ResolveFeedsTolerant(stage, competitionStages);
        var addressBySlot = new Dictionary<string, CupPlaceAddress>(StringComparer.Ordinal);

        // Topology from BracketPairs when present; else legacy adjacent layout.
        FillTopologyCupAddresses(stage, addressBySlot);

        var connections = BuildCupConnections(stage, addressBySlot);
        var feedWires = CupTreeReadSupport.BuildFeedWires(stage);

        var cases = stage.Slots
            .Select(slot =>
            {
                var feed = feedBySlot.GetValueOrDefault(slot.SlotKey);
                var hasAddress = addressBySlot.TryGetValue(slot.SlotKey, out var address);
                var occupantId = slot.EntryId
                    ?? CupInboundSlotEntryResolver.TryResolve(
                        stage,
                        slot.SlotKey,
                        competitionStages,
                        matchSummariesByStage);
                return new SchematicCaseDto(
                    new SchematicFormPositionDto(
                        FormKindCupSlot,
                        SlotKey: slot.SlotKey,
                        FixtureId: hasAddress ? address.FixtureId : null,
                        Side: hasAddress ? address.Side : null,
                        RoundOrder: hasAddress ? address.RoundOrder : null,
                        RoundName: hasAddress ? address.RoundName : null,
                        PairOrdinal: hasAddress ? address.PairOrdinal : null),
                    MapFeedOrigin(stage, feed, slot.SlotKey, competitionStages),
                    MapEntry(occupantId, entries),
                    MapAssignment(slot.EntryId, entries),
                    Placeable: CupPlaceableWire(stage, slot.SlotKey));
            })
            .ToArray();

        return new StageSchematicDto(
            stage.Id.Value,
            stage.CompetitionId.Value,
            stage.Name.Value,
            stage.Status,
            StructureFormatKind.Cup,
            cases,
            connections,
            CupRoundCount: stage.Rounds.Count,
            CupShape: CupTreeReadSupport.MapCupShape(stage),
            FeedWires: feedWires.Count == 0 ? null : feedWires);
    }

    private static StageSchematicDto AssembleSwiss(
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries)
    {
        var feedBySlot = ResolveFeedsTolerant(stage, competitionStages);
        var expected = ResolveExpectedFormParticipants(stage, competitionStages, entries);
        var pairBySlot = new Dictionary<string, (BracketPair Pair, string Side, int Ordinal)>(StringComparer.Ordinal);
        var orderedPairs = stage.BracketPairs
            .OrderBy(pair => pair.PairKey, BracketPairKeyComparer.Comparer)
            .ToArray();
        for (var index = 0; index < orderedPairs.Length; index++)
        {
            var pair = orderedPairs[index];
            var ordinal = orderedPairs.Length == 1 ? (int?)null : index + 1;
            pairBySlot[pair.SlotAKey] = (pair, "A", ordinal ?? 1);
            pairBySlot[pair.SlotBKey] = (pair, "B", ordinal ?? 1);
        }

        var cases = stage.Slots
            .Select(slot =>
            {
                if (!pairBySlot.TryGetValue(slot.SlotKey, out var address) || address.Pair is not { } pair)
                {
                    var exemptFeed = feedBySlot.GetValueOrDefault(slot.SlotKey);
                    return new SchematicCaseDto(
                        new SchematicFormPositionDto(
                            FormKindCupSlot,
                            SlotKey: slot.SlotKey,
                            RoundName: SwissExemptRoundName),
                        MapFeedOrigin(stage, exemptFeed, slot.SlotKey, competitionStages),
                        MapEntry(slot.EntryId, entries),
                        MapAssignment(slot.EntryId, entries),
                        Placeable: SwissCaseManuallyPlaceable(exemptFeed));
                }

                var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
                var feed = feedBySlot.GetValueOrDefault(slot.SlotKey);
                return new SchematicCaseDto(
                    new SchematicFormPositionDto(
                        FormKindCupSlot,
                        SlotKey: slot.SlotKey,
                        FixtureId: fixture?.Id.Value,
                        Side: address.Side,
                        RoundOrder: 0,
                        RoundName: "1",
                        PairOrdinal: orderedPairs.Length == 1 ? null : address.Ordinal),
                    MapFeedOrigin(stage, feed, slot.SlotKey, competitionStages),
                    MapEntry(slot.EntryId, entries),
                    MapAssignment(slot.EntryId, entries),
                    Placeable: SwissCaseManuallyPlaceable(feed));
            })
            .ToArray();

        var connections = orderedPairs
            .Select(pair =>
            {
                var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
                return new SchematicConnectionDto(
                    fixture?.Id.Value,
                    0,
                    pair.SlotAKey,
                    pair.SlotBKey,
                    fixture is null ? 0 : 1,
                    pair.PairKey);
            })
            .ToArray();

        return new StageSchematicDto(
            stage.Id.Value,
            stage.CompetitionId.Value,
            stage.Name.Value,
            stage.Status,
            StructureFormatKind.Swiss,
            cases,
            connections,
            SwissRoundCount: stage.SwissSettings?.RoundCount,
            ExpectedFormParticipants: expected);
    }

    private static bool SwissCaseManuallyPlaceable(SlotFeedResolution? feed) =>
        feed?.ContributingKinds.Any(kind => kind is FeedKind.Qualification or FeedKind.Progression) != true;

    private readonly record struct CupPlaceAddress(
        int RoundOrder,
        string RoundName,
        int? PairOrdinal,
        string Side,
        Guid? FixtureId);

    private static void RememberCupAddress(
        Dictionary<string, CupPlaceAddress> addressBySlot,
        string slotKey,
        CupPlaceAddress address) =>
        addressBySlot.TryAdd(slotKey, address);

    private static void AttachFixtureToCupAddress(
        Dictionary<string, CupPlaceAddress> addressBySlot,
        string slotKey,
        Guid fixtureId,
        int roundOrder,
        string roundName,
        int? pairOrdinal,
        string side)
    {
        if (addressBySlot.TryGetValue(slotKey, out var existing))
        {
            // Keep topology Round/Side/PairOrdinal; only attach fixture id.
            addressBySlot[slotKey] = existing with { FixtureId = fixtureId };
            return;
        }

        addressBySlot[slotKey] = new CupPlaceAddress(
            roundOrder,
            roundName,
            pairOrdinal,
            side,
            fixtureId);
    }

    /// <summary>
    /// Place addresses from BracketPairs when present; no invented adjacent pairs.
    /// </summary>
    private static void FillTopologyCupAddresses(
        Stage stage,
        Dictionary<string, CupPlaceAddress> addressBySlot)
    {
        if (stage.Rounds.Count == 0 || stage.Slots.Count == 0)
        {
            return;
        }

        if (stage.BracketPairs.Count > 0)
        {
            FillAddressesFromBracketPairs(stage, addressBySlot);
        }

        // No BracketPairs → no Side / PairOrdinal invention from slot order.
    }

    private static void FillAddressesFromBracketPairs(
        Stage stage,
        Dictionary<string, CupPlaceAddress> addressBySlot)
    {
        if (stage.CupShape is null)
        {
            const int roundOrder = 0;
            var roundName = stage.Rounds[0].Name;
            var ordered = stage.BracketPairs
                .OrderBy(pair => pair.PairKey, BracketPairKeyComparer.Comparer)
                .ToArray();
            var multi = ordered.Length > 1;
            for (var i = 0; i < ordered.Length; i++)
            {
                var pair = ordered[i];
                int? pairOrdinal = multi ? i + 1 : null;
                RememberCupAddress(
                    addressBySlot,
                    pair.SlotAKey,
                    new CupPlaceAddress(roundOrder, roundName, pairOrdinal, "A", FixtureId: null));
                RememberCupAddress(
                    addressBySlot,
                    pair.SlotBKey,
                    new CupPlaceAddress(roundOrder, roundName, pairOrdinal, "B", FixtureId: null));
            }

            return;
        }

        var roundOrdinal = new Dictionary<int, int>();
        var pairsByRound = stage.BracketPairs
            .GroupBy(pair => pair.IsThirdPlace ? CupShape.ThirdPlaceRoundNumber : pair.RoundNumber)
            .OrderBy(group => group.Key == CupShape.ThirdPlaceRoundNumber ? int.MaxValue : group.Key)
            .ToArray();
        foreach (var group in pairsByRound)
        {
            var roundNumber = group.Key;
            var round = CupBracketRoundMapping.ResolveRoundByCupTreeNumber(stage.Rounds, roundNumber);
            var roundName = round?.Name ?? $"Round {roundNumber}";
            var roundOrder = round is null
                ? roundOrdinal.GetValueOrDefault(roundNumber, roundOrdinal.Count)
                : CupTreeReadSupport.RoundDisplayOrder(stage, round);
            roundOrdinal[roundNumber] = roundOrder;
            var ordered = group.OrderBy(pair => pair.PairKey, BracketPairKeyComparer.Comparer).ToArray();
            var multi = ordered.Length > 1;
            for (var i = 0; i < ordered.Length; i++)
            {
                var pair = ordered[i];
                int? pairOrdinal = multi ? i + 1 : null;
                RememberCupAddress(
                    addressBySlot,
                    pair.SlotAKey,
                    new CupPlaceAddress(roundOrder, roundName, pairOrdinal, "A", FixtureId: null));
                RememberCupAddress(
                    addressBySlot,
                    pair.SlotBKey,
                    new CupPlaceAddress(roundOrder, roundName, pairOrdinal, "B", FixtureId: null));
            }
        }
    }

    /// <summary>
    /// Connections = BracketPairs (structure) with optional Fixture overlay; legacy unbound fixtures kept.
    /// </summary>
    private static List<SchematicConnectionDto> BuildCupConnections(
        Stage stage,
        Dictionary<string, CupPlaceAddress> addressBySlot)
    {
        var connections = new List<SchematicConnectionDto>();

        if (stage.BracketPairs.Count > 0)
        {
            var orderedPairs = stage.BracketPairs
                .OrderBy(pair => pair.PairKey, BracketPairKeyComparer.Comparer)
                .ToArray();
            var pairsByRoundOrdinal = orderedPairs
                .GroupBy(pair => pair.IsThirdPlace ? CupShape.ThirdPlaceRoundNumber : pair.RoundNumber)
                .OrderBy(group => group.Key == CupShape.ThirdPlaceRoundNumber ? int.MaxValue : group.Key)
                .ToDictionary(group => group.Key, group => group.OrderBy(pair => pair.PairKey, BracketPairKeyComparer.Comparer).ToArray());
            foreach (var group in pairsByRoundOrdinal)
            {
                var round = stage.CupShape is not null
                    ? CupBracketRoundMapping.ResolveRoundByCupTreeNumber(stage.Rounds, group.Key)
                    : stage.Rounds.ElementAtOrDefault(0);
                var roundOrder = round is null ? 0 : CupTreeReadSupport.RoundDisplayOrder(stage, round);
                var roundName = round?.Name ?? stage.Rounds[0].Name;
                var pairs = group.Value;
                for (var i = 0; i < pairs.Length; i++)
                {
                    var pair = pairs[i];
                    var fixture = stage.FindFixtureByBracketPairKey(pair.PairKey);
                    var matchNumber = 0;
                    if (fixture is not null)
                    {
                        matchNumber = i + 1;
                        var pairOrdinal = multiPairOrdinal(pairs.Length, i);
                        AttachFixtureToCupAddress(
                            addressBySlot,
                            pair.SlotAKey,
                            fixture.Id.Value,
                            roundOrder,
                            roundName,
                            pairOrdinal,
                            "A");
                        AttachFixtureToCupAddress(
                            addressBySlot,
                            pair.SlotBKey,
                            fixture.Id.Value,
                            roundOrder,
                            roundName,
                            pairOrdinal,
                            "B");
                    }

                    connections.Add(
                        new SchematicConnectionDto(
                            fixture?.Id.Value,
                            roundOrder,
                            pair.SlotAKey,
                            pair.SlotBKey,
                            matchNumber,
                            pair.PairKey));
                }
            }

            return connections;
        }

        // No BracketPairs: emit fixture wires only (do not invent structural pairs).
        for (var roundOrder = 0; roundOrder < stage.Rounds.Count; roundOrder++)
        {
            var round = stage.Rounds[roundOrder];
            var fixtures = OrderedFixtures(round);
            for (var fixtureIndex = 0; fixtureIndex < fixtures.Count; fixtureIndex++)
            {
                var fixture = fixtures[fixtureIndex];
                if (fixture.SlotAKey is not null && fixture.SlotBKey is not null)
                {
                    connections.Add(
                        new SchematicConnectionDto(
                            fixture.Id.Value,
                            roundOrder,
                            fixture.SlotAKey,
                            fixture.SlotBKey,
                            fixtureIndex + 1,
                            fixture.BracketPairKey));
                    AttachFixtureToCupAddress(
                        addressBySlot,
                        fixture.SlotAKey,
                        fixture.Id.Value,
                        roundOrder,
                        round.Name,
                        fixtures.Count > 1 ? fixtureIndex + 1 : null,
                        "A");
                    AttachFixtureToCupAddress(
                        addressBySlot,
                        fixture.SlotBKey,
                        fixture.Id.Value,
                        roundOrder,
                        round.Name,
                        fixtures.Count > 1 ? fixtureIndex + 1 : null,
                        "B");
                    continue;
                }

                if (fixture.MatchIds.Count > 0)
                {
                    connections.Add(
                        new SchematicConnectionDto(
                            fixture.Id.Value,
                            roundOrder,
                            SlotAKey: null,
                            SlotBKey: null,
                            fixtureIndex + 1));
                }
            }
        }

        return connections;

        static int? multiPairOrdinal(int pairCount, int index) =>
            pairCount > 1 ? index + 1 : null;
    }

    /// <summary>
    /// Read-model resolve: an invalid feed graph (e.g. dangling qualification target)
    /// degrades to "no feed info" instead of failing the schematic.
    /// </summary>
    private static Dictionary<string, SlotFeedResolution> ResolveFeedsTolerant(
        Stage stage,
        IReadOnlyList<Stage> competitionStages)
    {
        try
        {
            var snapshot = SlotFeedSnapshotAssembler.Assemble(stage, competitionStages);
            return SlotFeedResolver.ResolveAll(snapshot)
                .ToDictionary(resolution => resolution.SlotKey, StringComparer.Ordinal);
        }
        catch (ApplicationFailureException)
        {
            return [];
        }
        catch (DomainException)
        {
            return [];
        }
    }

    private static StageSchematicDto AssembleGroups(
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries,
        IReadOnlyList<MatchSummaryRow> matchRows,
        bool includeGroupSeatModes)
    {
        var perGroup = stage.PlacesPerGroup;
        if (stage.Groups.Count == 0 || perGroup is null or < 1)
        {
            return Empty(stage, StructureFormatKind.Groups);
        }

        var pendingByGroup = CollectGroupPendingFeeds(stage, competitionStages);
        var snapshots = MaterializedParticipantSnapshots.FromSummaryRows(matchRows);
        var composition = stage.CompositionEntries.Select(entry => entry.EntryId).ToHashSet();
        var cases = new List<SchematicCaseDto>();
        foreach (var group in stage.Groups)
        {
            var pending = pendingByGroup.GetValueOrDefault(group.Id.Value) ?? [];
            var pendingIndex = 0;
            var seatCount = Math.Max(perGroup.Value, group.EntryIds.Count);
            for (var index = 1; index <= seatCount; index++)
            {
                EntryId? placed = index <= group.EntryIds.Count
                    ? group.EntryIds[index - 1]
                    : null;

                // Empty seats absorb pending ForGroup WhoFeeds (same bag idea as Champ/Swiss).
                // Occupied seats stay occupancy-only — no Path→Place k address.
                SchematicFeedOriginDto? feedOrigin = null;
                if (placed is null && pendingIndex < pending.Count)
                {
                    feedOrigin = pending[pendingIndex++];
                }

                string? seatMode = null;
                bool? canClear = null;
                bool? excess = null;
                bool? outsideComposition = null;
                if (includeGroupSeatModes)
                {
                    var seat = ManualGroupSeatRules.Project(
                        stage,
                        competitionStages,
                        group,
                        index,
                        placed,
                        composition,
                        snapshots,
                        pending.Count);
                    seatMode = seat.SeatMode;
                    canClear = seat.CanClear;
                    excess = seat.Excess;
                    outsideComposition = seat.OutsideComposition;
                }

                cases.Add(
                    new SchematicCaseDto(
                        new SchematicFormPositionDto(
                            FormKindGroupPlace,
                            GroupId: group.Id.Value,
                            GroupName: group.Name,
                            Index: index),
                        FeedOrigin: feedOrigin,
                        MapEntry(placed, entries),
                        MapAssignment(placed, entries),
                        seatMode,
                        canClear,
                        excess,
                        outsideComposition));
            }
        }

        // GroupFeeds kept for API compat; Structure SPA paints WhoFeeds on cases only.
        var groupFeeds = ResolveGroupFeeds(pendingByGroup);

        return new StageSchematicDto(
            stage.Id.Value,
            stage.CompetitionId.Value,
            stage.Name.Value,
            stage.Status,
            StructureFormatKind.Groups,
            cases,
            [],
            GroupFeeds: groupFeeds);
    }

    /// <summary>
    /// Unresolved Qual/Prog ForGroup destinations, ordered per group (one seat each while still pending).
    /// </summary>
    private static Dictionary<Guid, List<SchematicFeedOriginDto>> CollectGroupPendingFeeds(
        Stage target,
        IReadOnlyList<Stage> competitionStages)
    {
        var candidates = new Dictionary<Guid, List<SchematicFeedOriginDto>>();
        foreach (var feed in GroupPendingFeeds.List(target, competitionStages))
        {
            var groupId = feed.GroupId.Value;
            var origin = feed.Qualification is { } qualification
                ? MapQualificationPathOrigin(qualification, feed.Source, groupId)
                : MapProgressionPathOrigin(feed.Progression!, feed.Source, competitionStages, groupId);
            AddGroupFeedCandidate(candidates, groupId, origin);
        }

        var result = new Dictionary<Guid, List<SchematicFeedOriginDto>>();
        foreach (var (groupId, origins) in candidates)
        {
            var ordered = origins
                .OrderBy(o => o.PathOrder ?? int.MaxValue)
                .ThenBy(o => o.SourcePairKey ?? string.Empty, BracketPairKeyComparer.Comparer)
                .ThenBy(o => o.SourceStageId ?? Guid.Empty)
                .ToList();
            result[groupId] = ordered;
        }

        return result;
    }

    /// <summary>
    /// One representative origin per group when a single Qual/Prog mechanism feeds that poule.
    /// </summary>
    private static List<SchematicGroupFeedDto> ResolveGroupFeeds(
        Dictionary<Guid, List<SchematicFeedOriginDto>> pendingByGroup)
    {
        var result = new List<SchematicGroupFeedDto>();
        foreach (var (groupId, origins) in pendingByGroup)
        {
            var byMechanism = origins
                .GroupBy(o => (o.Kind, o.SourceStageId))
                .ToArray();
            if (byMechanism.Length != 1)
            {
                continue;
            }

            result.Add(new SchematicGroupFeedDto(groupId, byMechanism[0].First()));
        }

        return result;
    }

    private static void AddGroupFeedCandidate(
        Dictionary<Guid, List<SchematicFeedOriginDto>> candidates,
        Guid groupId,
        SchematicFeedOriginDto origin)
    {
        if (!candidates.TryGetValue(groupId, out var list))
        {
            list = [];
            candidates[groupId] = list;
        }

        list.Add(origin);
    }

    private static SchematicFeedOriginDto MapQualificationPathOrigin(
        QualificationPath path,
        Stage sourceStage,
        Guid? destinationGroupId)
    {
        string? groupName = null;
        if (path.Source.GroupId is { } sourceGroupId)
        {
            groupName = sourceStage.Groups.FirstOrDefault(g => g.Id.Equals(sourceGroupId))?.Name;
        }

        return new SchematicFeedOriginDto(
            FeedKind.Qualification,
            SourceStageId: sourceStage.Id.Value,
            SourceStageName: sourceStage.Name.Value,
            PathOrder: path.Order,
            SelectionMode: path.Selection.Mode,
            SelectionValue: path.Selection.Value,
            SelectionEndValue: path.Selection.EndValue,
            RankingScope: path.Source.Scope,
            GroupId: path.Source.GroupId?.Value,
            GroupName: groupName,
            AcrossGroupsPosition: path.Source.AcrossGroupsPosition,
            DestinationGroupId: destinationGroupId);
    }

    /// <summary>
    /// Championship / Swiss: RosterPlace 1..N as a bag projection of
    /// <see cref="StageSchematicDto.ExpectedFormParticipants"/> (non-addressing order).
    /// Pending ForForm intentions carry FeedOrigin on the case for Structure chrome only —
    /// never a Path→RosterPlace address.
    /// </summary>
    private static StageSchematicDto AssembleRosterCapacity(
        Stage stage,
        Competition competition,
        IReadOnlyList<Stage> competitionStages,
        StructureFormatKind format,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries,
        int? championshipSwissExpectedOccupancy = null)
    {
        var expected = ResolveExpectedFormParticipants(stage, competitionStages, entries);
        var places = championshipSwissExpectedOccupancy is { } expectedOccupancy
            ? ChampionshipSwissPhasePlaces.ResolvePlacesN(
                competition,
                stage,
                competitionStages,
                expectedOccupancy)
            : ResolvePlaces(competition, stage, format, competitionStages);
        if (places is null or < 1)
        {
            return Empty(stage, format) with { ExpectedFormParticipants = expected };
        }

        List<(EntryId? EntryId, SchematicFeedOriginDto? PendingOrigin)> bag =
        [
            with(expected.Resolved.Count + expected.Pending.Count),
            .. stage.CompositionEntries.Select(compositionEntry =>
                    ((EntryId? EntryId, SchematicFeedOriginDto? PendingOrigin))(compositionEntry.EntryId, null))
                .Union(expected.Pending.Select(pending =>
                    ((EntryId? EntryId, SchematicFeedOriginDto? PendingOrigin))(null, pending)))
        ];

        var cases = Enumerable
            .Range(1, places.Value)
            .Select(index =>
            {
                if (index > bag.Count)
                {
                    return new SchematicCaseDto(
                        new SchematicFormPositionDto(FormKindRosterPlace, Index: index),
                        FeedOrigin: null,
                        Entry: null,
                        Assignment: null);
                }

                var (entryId, pendingOrigin) = bag[index - 1];
                return new SchematicCaseDto(
                    new SchematicFormPositionDto(FormKindRosterPlace, Index: index),
                    FeedOrigin: pendingOrigin,
                    MapEntry(entryId, entries),
                    MapAssignment(entryId, entries));
            })
            .ToArray();

        return new StageSchematicDto(
            stage.Id.Value,
            stage.CompetitionId.Value,
            stage.Name.Value,
            stage.Status,
            format,
            cases,
            [],
            SwissRoundCount: stage.SwissSettings?.RoundCount,
            ExpectedFormParticipants: expected);
    }

    /// <summary>
    /// Resolved = Composition; Pending = inbound ForForm paths without resolution provenance.
    /// </summary>
    private static ExpectedFormParticipantsDto ResolveExpectedFormParticipants(
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries)
    {
        var resolved = stage.CompositionEntries
            .Select(compositionEntry =>
            {
                var entryId = compositionEntry.EntryId;
                return new ExpectedResolvedFormParticipantDto(
                    MapEntry(entryId, entries)!,
                    MapAssignment(entryId, entries));
            })
            .ToArray();

        var applied = stage.FormPathResolutions
            .Select(resolution => resolution.PathFingerprint)
            .ToHashSet(StringComparer.Ordinal);

        var pending = new List<SchematicFeedOriginDto>();
        foreach (var source in competitionStages)
        {
            if (source.Regulation.QualificationRules is { } qualification)
            {
                pending.AddRange(from path in qualification.Paths
                                 where path.Destination.StageId.Equals(stage.Id) && path.Destination.TargetsForm
                                 let fingerprint = FormPathResolutionKey.FromQualification(source.Id, path)
                                 where !applied.Contains(fingerprint)
                                 select MapQualificationPathOrigin(path, source, destinationGroupId: null));
            }

            if (source.Regulation.ProgressionRules is not { } progression)
            {
                continue;
            }

            pending.AddRange(from path in progression.Paths
                             where path.Destination.StageId.Equals(stage.Id) && path.Destination.TargetsForm
                             let fingerprint = FormPathResolutionKey.FromProgression(source.Id, path)
                             where !applied.Contains(fingerprint)
                             select MapProgressionPathOrigin(path, source, competitionStages, destinationGroupId: null));
        }

        var orderedPending =
            pending
                .OrderBy(o => o.PathOrder ?? int.MaxValue)
                .ThenBy(o => o.SourcePairKey ?? string.Empty, BracketPairKeyComparer.Comparer)
                .ThenBy(o => o.SourceStageId ?? Guid.Empty)
                .ToArray();

        return new ExpectedFormParticipantsDto(resolved, orderedPending);
    }

    /// <summary>
    /// Stable 1-based Match #n within the fixture's round (ordered by FixtureId).
    /// </summary>
    private static int? FindFixtureNumber(
        StageId sourceStageId,
        FixtureId fixtureId,
        IReadOnlyList<Stage> competitionStages)
    {
        var source = competitionStages.FirstOrDefault(s => s.Id.Equals(sourceStageId));
        if (source is null)
        {
            return null;
        }

        foreach (var round in source.Rounds)
        {
            var fixtures = OrderedFixtures(round);
            for (var index = 0; index < fixtures.Count; index++)
            {
                if (fixtures[index].Id.Equals(fixtureId))
                {
                    return index + 1;
                }
            }
        }

        return null;
    }

    private static IReadOnlyList<Fixture> OrderedFixtures(Round round) =>
        ConfrontationDisplayOrdinal.FixturesInRoundDisplayOrder(round);

    private static BracketPairSlotFeed? TryResolveCupFormFeed(Stage stage, string slotKey)
    {
        if (stage.CupShape is null)
        {
            return null;
        }

        var normalized = Slot.NormalizeKey(slotKey);
        foreach (var pair in stage.BracketPairs)
        {
            if (pair.SlotAFeed is not null
                && string.Equals(Slot.NormalizeKey(pair.SlotAKey), normalized, StringComparison.Ordinal))
            {
                return pair.SlotAFeed;
            }

            if (pair.SlotBFeed is not null
                && string.Equals(Slot.NormalizeKey(pair.SlotBKey), normalized, StringComparison.Ordinal))
            {
                return pair.SlotBFeed;
            }
        }

        return null;
    }

    private static SchematicFeedOriginDto? MapFeedOrigin(
        Stage stage,
        SlotFeedResolution? resolution,
        string slotKey,
        IReadOnlyList<Stage> competitionStages)
    {
        var cupFormFeed = TryResolveCupFormFeed(stage, slotKey);
        if (cupFormFeed is not null)
        {
            return CupTreeReadSupport.MapCupFormFeedOrigin(stage, slotKey, cupFormFeed, competitionStages);
        }

        if (resolution is null ||
            resolution.Status != FeedResolutionStatus.Unique ||
            resolution.Source is null)
        {
            return null;
        }

        var source = resolution.Source;
        return source.Kind switch
        {
            FeedKind.Direct => new SchematicFeedOriginDto(
                FeedKind.Direct,
                ConfiguredEntryId: source.Direct!.ConfiguredEntryId.Value,
                SlotKey: slotKey),
            FeedKind.Draw => new SchematicFeedOriginDto(
                FeedKind.Draw,
                DrawId: source.Draw!.DrawId.Value,
                SlotKey: slotKey),
            FeedKind.Progression => MapProgressionFeedRef(
                source.Progression!,
                slotKey,
                competitionStages),
            FeedKind.Qualification => MapQualificationOrigin(
                source.Qualification!,
                slotKey,
                competitionStages),
            _ => null
        };
    }

    private static SchematicFeedOriginDto MapProgressionPathOrigin(
        ProgressionPath path,
        Stage sourceStage,
        IReadOnlyList<Stage> competitionStages,
        Guid? destinationGroupId)
    {
        var fixture = ResolveFixtureFromSourcePairKey(sourceStage, path.SourcePairKey);
        return new SchematicFeedOriginDto(
            FeedKind.Progression,
            SourceStageId: sourceStage.Id.Value,
            SourceStageName: sourceStage.Name.Value,
            SourcePairKey: path.SourcePairKey,
            SourceFixtureNumber: fixture is null ? null : FindFixtureNumber(sourceStage.Id, fixture.Id, competitionStages),
            Outcome: path.Outcome,
            DestinationGroupId: destinationGroupId);
    }

    private static SchematicFeedOriginDto MapProgressionFeedRef(
        ProgressionFeedRef progression,
        string slotKey,
        IReadOnlyList<Stage> competitionStages)
    {
        var sourceStage = competitionStages.FirstOrDefault(s => s.Id.Equals(progression.SourceStageId));
        var fixture = sourceStage is null
            ? null
            : ResolveFixtureFromSourcePairKey(sourceStage, progression.SourcePairKey);
        return new SchematicFeedOriginDto(
            FeedKind.Progression,
            SourceStageId: progression.SourceStageId.Value,
            SourceStageName: FindStageName(progression.SourceStageId, competitionStages),
            SourcePairKey: progression.SourcePairKey,
            SourceFixtureNumber: fixture is null || sourceStage is null ? null : FindFixtureNumber(progression.SourceStageId, fixture.Id, competitionStages),
            Outcome: progression.Outcome,
            SlotKey: slotKey);
    }

    private static Fixture? ResolveFixtureFromSourcePairKey(Stage stage, string sourcePairKey) =>
        stage.FindFixtureByBracketPairKey(sourcePairKey);

    private static string? FindStageName(
        StageId stageId,
        IReadOnlyList<Stage> competitionStages) =>
        competitionStages.FirstOrDefault(s => s.Id.Equals(stageId))?.Name.Value;

    private static SchematicFeedOriginDto MapQualificationOrigin(
        QualificationFeedRef qualification,
        string slotKey,
        IReadOnlyList<Stage> competitionStages)
    {
        var sourceStage = competitionStages.FirstOrDefault(s => s.Id.Equals(qualification.SourceStageId));
        var path = sourceStage?.Regulation.QualificationRules?.Paths
            .FirstOrDefault(p => p.Order == qualification.PathOrder);

        string? groupName = null;
        if (path?.Source.GroupId is { } groupId && sourceStage is not null)
        {
            groupName = sourceStage.Groups.FirstOrDefault(g => g.Id.Equals(groupId))?.Name;
        }

        return new SchematicFeedOriginDto(
            FeedKind.Qualification,
            SourceStageId: qualification.SourceStageId.Value,
            SourceStageName: sourceStage?.Name.Value,
            PathOrder: qualification.PathOrder,
            SelectionMode: path?.Selection.Mode,
            SelectionValue: path?.Selection.Value,
            SelectionEndValue: path?.Selection.EndValue,
            RankingScope: path?.Source.Scope,
            GroupId: path?.Source.GroupId?.Value,
            GroupName: groupName,
            AcrossGroupsPosition: path?.Source.AcrossGroupsPosition,
            SlotKey: slotKey);
    }

    private static SchematicEntryRefDto? MapEntry(
        EntryId? entryId,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries) =>
        entryId is not { } id
            ? null
            : !entries.TryGetValue(id, out var entry) ? new SchematicEntryRefDto(id.Value, null) : new SchematicEntryRefDto(id.Value, entry.DisplayName, entry.Status);

    private static SchematicParticipantRefDto? MapAssignment(
        EntryId? entryId,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries)
    {
        if (entryId is not { } id)
        {
            return null;
        }

        var side = EntryDisplayNames.ToSide(entries, id);
        return new SchematicParticipantRefDto(
            id.Value,
            side.DisplayName,
            side.ShortName,
            side.LogoMediaId,
            side.PrimaryColor,
            side.SecondaryColor);
    }

    private static int? ResolvePlaces(
        Competition competition,
        Stage stage,
        StructureFormatKind format,
        IReadOnlyList<Stage> competitionStages) =>
        format switch
        {
            StructureFormatKind.Cup => ResolveCupEntryPlaces(stage),
            StructureFormatKind.Championship or StructureFormatKind.Swiss =>
                ChampionshipSwissPhasePlaces.ResolvePlacesN(competition, stage, competitionStages),
            StructureFormatKind.Groups => ResolveGroupsPlaces(stage),
            _ => null
        };

    /// <summary>
    /// Cup Places N = entry places (see StructureViewAssembler). Used only when Cup needs
    /// a places figure; schematic cases remain all form units (<c>slotCount</c>).
    /// </summary>
    private static int? ResolveCupEntryPlaces(Stage stage) => CupEntryPlaces.Resolve(stage);

    private static int? ResolveGroupsPlaces(Stage stage)
    {
        if (stage.Groups.Count == 0)
        {
            return null;
        }

        var perGroup = stage.PlacesPerGroup;
        return perGroup is null or < 1 ? null : stage.Groups.Count * perGroup.Value;
    }

    private static bool? CupPlaceableWire(Stage stage, string slotKey) =>
        stage.IsPlaceableSlot(slotKey) ? null : false;
}
