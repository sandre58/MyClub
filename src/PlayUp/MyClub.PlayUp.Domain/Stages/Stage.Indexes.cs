// -----------------------------------------------------------------------
// <copyright file="Stage.Indexes.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    private int _lookupGeneration;
    private Dictionary<string, Slot>? _slotsByKey;
    private int _slotsByKeyGeneration = -1;
    private Dictionary<string, EntryId?>? _slotOccupantsByKey;
    private int _slotOccupantsByKeyGeneration = -1;
    private EntryRoundShape? _cachedEntryRoundShape;
    private int _entryRoundShapeGeneration = -1;
    private Dictionary<string, Fixture>? _fixtureByBracketPairKey;
    private int _fixtureByBracketPairKeyGeneration = -1;
    private HashSet<MatchId>? _attachedMatchIds;
    private int _attachedMatchIdsGeneration = -1;
    private Dictionary<MatchId, MatchPlacement>? _matchPlacementByMatchId;
    private int _matchPlacementByMatchIdGeneration = -1;

    /// <summary>
    /// Drops lazily built lookup tables after a structural or resolution mutation.
    /// </summary>
    private void InvalidateLookupCaches() => _lookupGeneration++;

    private Dictionary<string, Slot> SlotsByKey
    {
        get
        {
            if (_slotsByKey is not null && _slotsByKeyGeneration == _lookupGeneration)
            {
                return _slotsByKey;
            }

            var map = new Dictionary<string, Slot>(_slots.Count, StringComparer.Ordinal);
            foreach (var slot in _slots)
            {
                map[slot.SlotKey] = slot;
            }

            _slotsByKey = map;
            _slotsByKeyGeneration = _lookupGeneration;
            return map;
        }
    }

    /// <summary>
    /// Gets current slot occupants keyed by normalized slot key (not EF-mapped).
    /// </summary>
    internal IReadOnlyDictionary<string, EntryId?> SlotOccupantsSnapshot
    {
        get
        {
            if (_slotOccupantsByKey is not null && _slotOccupantsByKeyGeneration == _lookupGeneration)
            {
                return _slotOccupantsByKey;
            }

            var map = new Dictionary<string, EntryId?>(_slots.Count, StringComparer.Ordinal);
            foreach (var slot in _slots)
            {
                map[slot.SlotKey] = slot.EntryId;
            }

            _slotOccupantsByKey = map;
            _slotOccupantsByKeyGeneration = _lookupGeneration;
            return map;
        }
    }

    /// <summary>
    /// Cached entry-round shape (Cup classifier or Swiss pairs + orphan).
    /// </summary>
    internal EntryRoundShape GetEntryRoundShape()
    {
        if (_cachedEntryRoundShape is not null && _entryRoundShapeGeneration == _lookupGeneration)
        {
            return _cachedEntryRoundShape;
        }

        _cachedEntryRoundShape = EntryRoundShape.For(this);
        _entryRoundShapeGeneration = _lookupGeneration;
        return _cachedEntryRoundShape;
    }

    private Dictionary<string, Fixture> FixtureByBracketPairKey
    {
        get
        {
            if (_fixtureByBracketPairKey is not null && _fixtureByBracketPairKeyGeneration == _lookupGeneration)
            {
                return _fixtureByBracketPairKey;
            }

            var map = new Dictionary<string, Fixture>(StringComparer.Ordinal);
            foreach (var fixture in EnumerateFixtures())
            {
                if (fixture.BracketPairKey is not { } key)
                {
                    continue;
                }

                map.TryAdd(key, fixture);
            }

            _fixtureByBracketPairKey = map;
            _fixtureByBracketPairKeyGeneration = _lookupGeneration;
            return map;
        }
    }

    private HashSet<MatchId> AttachedMatchIds
    {
        get
        {
            if (_attachedMatchIds is not null && _attachedMatchIdsGeneration == _lookupGeneration)
            {
                return _attachedMatchIds;
            }

            var set = new HashSet<MatchId>();
            foreach (var fixture in EnumerateFixtures())
            {
                foreach (var attachment in fixture.Attachments)
                {
                    set.Add(attachment.MatchId);
                }
            }

            _attachedMatchIds = set;
            _attachedMatchIdsGeneration = _lookupGeneration;
            return set;
        }
    }

    private Dictionary<MatchId, MatchPlacement> MatchPlacementByMatchId
    {
        get
        {
            if (_matchPlacementByMatchId is not null && _matchPlacementByMatchIdGeneration == _lookupGeneration)
            {
                return _matchPlacementByMatchId;
            }

            var map = new Dictionary<MatchId, MatchPlacement>(_matchPlacements.Count);
            foreach (var placement in _matchPlacements)
            {
                map[placement.MatchId] = placement;
            }

            _matchPlacementByMatchId = map;
            _matchPlacementByMatchIdGeneration = _lookupGeneration;
            return map;
        }
    }
}
