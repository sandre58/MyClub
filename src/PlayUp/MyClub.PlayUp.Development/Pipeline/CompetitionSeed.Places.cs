// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.Places.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Pipeline;

public sealed partial class CompetitionSeed
{
    /// <summary>
    /// Puts every Active entry in the primary stage Affectation, then spreads them over groups
    /// (round-robin in registration order) when the stage has groups.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AssignAllEntriesAsync(CancellationToken cancellationToken = default) =>
        await AssignEntriesAsync(.., cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Same as <see cref="AssignAllEntriesAsync"/> for the active entries in <paramref name="registrations" />
    /// (registration order), e.g. group-stage teams versus teams entering a later stage directly.
    /// </summary>
    /// <param name="registrations">Range over active entries in registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AssignEntriesAsync(Range registrations,
        CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var entryIds = await AffectAsync(registrations, cancellationToken).ConfigureAwait(false);

        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        if (IsCup(stage))
        {
            await DrawSlotsAsync(stageId, cancellationToken).ConfigureAwait(false);
            return this;
        }

        var groups = stage.Groups.Select(group => group.Id).ToArray();
        for (var g = 0; g < groups.Length; g++)
        {
            var members = entryIds.Where((_, index) => index % groups.Length == g).ToArray();
            await _useCases.AssignEntriesToGroupAsync(stageId, groups[g], members, cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Sets the current stage's affectation (composition) to the active entries in
    /// <paramref name="registrations" />, without placing them on groups or places.
    /// </summary>
    /// <param name="registrations">Range over active entries in registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AffectEntriesAsync(Range registrations,
        CancellationToken cancellationToken = default)
    {
        await AffectAsync(registrations, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Places the given active entries (registration order) in one group of the current stage.</summary>
    /// <param name="groupIndex">Group index, groups ordered by name.</param>
    /// <param name="registrations">Range over active entries in registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaceInGroupAsync(
        int groupIndex,
        Range registrations,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var group = stage.Groups.OrderBy(g => g.Name, StringComparer.Ordinal).ElementAt(groupIndex);
        var entryIds = (await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false))[registrations];
        await _useCases.AssignEntriesToGroupAsync(stage.Id, group.Id, entryIds, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Places active entries (registration order) by hand on the first <paramref name="pairCount" />
    /// entry-round pairs of the current knockout stage, A then B (<c>AssignEntryToSlot</c>).
    /// </summary>
    /// <param name="pairCount">Pairs to fill, in pair-key order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaceOnPairsAsync(int pairCount, CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var keys = await PairSlotKeysAsync(stageId, cancellationToken).ConfigureAwait(false);
        var entryIds = await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false);
        var slots = keys.Take(pairCount).SelectMany(pair => new[] { pair.A, pair.B }).ToArray();
        Tick(TimeSpan.FromMinutes(5));
        for (var index = 0; index < slots.Length; index++)
        {
            await _useCases.AssignEntryToSlotAsync(stageId, slots[index], entryIds[index], null, cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Product Slot Draw on the current stage's places: Random draw rules, then the default inputs
    /// (partial when some places are already filled), generate, publish and apply.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> DrawPlacesAsync(CancellationToken cancellationToken = default)
    {
        await DrawSlotsAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Places the entry registered at <paramref name="registrationIndex" /> on the place at
    /// <paramref name="placeIndex" /> (pair-key order, A then B) of the current knockout stage (<c>AssignEntryToSlot</c>).
    /// </summary>
    /// <param name="placeIndex">0-based place index.</param>
    /// <param name="registrationIndex">0-based registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaceEntryAsync(
        int placeIndex,
        int registrationIndex,
        CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var keys = await PairSlotKeysAsync(stageId, cancellationToken).ConfigureAwait(false);
        var place = keys.SelectMany(pair => new[] { pair.A, pair.B }).ElementAt(placeIndex);
        var entryId = (await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false))[registrationIndex];
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.AssignEntryToSlotAsync(stageId, place, entryId, null, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Entry on the place at <paramref name="placeIndex" /> (pair-key order) of a knockout stage.</summary>
    /// <param name="stageId">Knockout stage.</param>
    /// <param name="placeIndex">0-based place index.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The occupant.</returns>
    public async Task<EntryId> PlaceOccupantAsync(
        StageId stageId,
        int placeIndex,
        CancellationToken cancellationToken = default)
    {
        var keys = await PairSlotKeysAsync(stageId, cancellationToken).ConfigureAwait(false);
        var place = keys.SelectMany(pair => new[] { pair.A, pair.B }).ElementAt(placeIndex);
        var stage = await _context.Stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
        return stage.FindSlot(place)?.EntryId ?? throw new InvalidOperationException($"Place '{place}' is empty.");
    }

    /// <summary>
    /// Fills every empty first-round place of the current knockout stage by hand, with the active entries
    /// not already on one of its places, in registration order (<c>ReplaceStageManualEntries</c>,
    /// then <c>AssignEntryToSlot</c>).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> FillEmptyPlacesAsync(CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var keys = await PairSlotKeysAsync(stage.Id, cancellationToken).ConfigureAwait(false);
        var placed = stage.Slots.Where(slot => slot.EntryId is not null).Select(slot => slot.EntryId!.Value)
            .ToHashSet();
        string[] empty =
            [.. keys.SelectMany(pair => new[] { pair.A, pair.B }).Where(key => stage.FindSlot(key)?.EntryId is null)];
        EntryId[] entries =
        [
            .. (await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false)).Where(id => !placed.Contains(id))
            .Take(empty.Length)
        ];
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageManualEntriesAsync(stage.Id, entries, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        for (var index = 0; index < entries.Length; index++)
        {
            await _useCases.AssignEntryToSlotAsync(stage.Id, empty[index], entries[index], null, cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Product Slot Draw on a cup stage: Random draw rules → create → generate → publish and apply.
    /// Reproducible because the seed's executor draws from a seeded random source.
    /// </summary>
    private async Task DrawSlotsAsync(StageId stageId, CancellationToken cancellationToken)
    {
        Tick(TimeSpan.FromMinutes(5));
        var stage = await _context.Stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
            .ConfigureAwait(false);
        if (stage?.Regulation.DrawRules is null)
        {
            // Draw rules are a structure edit: only possible before the competition starts.
            await _useCases.ReplaceStageDrawRulesAsync(stageId, new DrawRules(DrawMode.Random), cancellationToken)
                .ConfigureAwait(false);
        }

        // Places already filled (auto placed qualification) stay out of the pool: partial draw.
        var intent = stage?.Slots.Any(slot => slot.EntryId is not null) == true
            ? DrawInputsIntent.Partial
            : DrawInputsIntent.Default;
        var draw = await _useCases
            .CreateDrawAsync(stageId, DrawResolutionKind.Slot, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var drawId = new DrawId(draw.DrawId);
        await _useCases.ConfigureDrawInputsAsync(stageId, drawId, intent, cancellationToken).ConfigureAwait(false);
        await _useCases.GenerateDrawAsync(stageId, drawId, cancellationToken).ConfigureAwait(false);
        await _useCases.PublishAndApplyDrawAsync(stageId, drawId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Entry-round pairs of a knockout stage, in pair-key order.</summary>
    private async Task<(string A, string B)[]> PairSlotKeysAsync(StageId stageId, CancellationToken cancellationToken)
    {
        var stage = await _context.Stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
        var firstRound = stage.BracketPairs.Min(pair => pair.RoundNumber);
        return
        [
            .. stage.BracketPairs
                .Where(pair => pair.RoundNumber == firstRound && !pair.IsThirdPlace)
                .OrderBy(pair => pair.PairKey, StringComparer.Ordinal)
                .Select(pair => (pair.SlotAKey, pair.SlotBKey))
        ];
    }

    private async Task<EntryId[]> AffectAsync(Range registrations, CancellationToken cancellationToken)
    {
        var entryIds = (await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false))[registrations];
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageManualEntriesAsync(RequireStage(), entryIds, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return entryIds;
    }
}
