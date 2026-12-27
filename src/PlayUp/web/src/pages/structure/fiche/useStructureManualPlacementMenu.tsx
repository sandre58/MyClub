import type { UseQueryResult } from '@tanstack/react-query';
import { useMemo, type Dispatch, type SetStateAction } from 'react';
import type { TFunction } from 'i18next';
import type { fetchStageSchematic } from '../../../api';
import { TeamCrest } from '../../../playup-ui/TeamCrest';
import type {
  SchematicCase,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import {
  canShowManualPlacementTargetMenu,
  listGroupManualPlacementMenuItems,
} from '../../../model/structure/draw/manualGroupPlacementUi';
import {
  listManualPlacementMenuItemsForFormat,
  listManualPlacesForFormat,
} from '../../../model/structure/draw/manualPlacementUi';

/** "Place manually" menu targets; the placement dialog state stays with the caller. */
export function useStructureManualPlacementMenu({
  data,
  stage,
  schematicQuery,
  t,
  setGroupPlace,
  setFixedGroupId,
  setGroupSession,
  setGroupOpen,
  setManualSlotKey,
  setManualOpen,
}: {
  data: StructureView;
  stage: StructureStageHubSummary | null;
  schematicQuery: Pick<
    UseQueryResult<Awaited<ReturnType<typeof fetchStageSchematic>>>,
    'data' | 'isSuccess'
  >;
  t: TFunction<'structure'>;
  setGroupPlace: Dispatch<SetStateAction<SchematicCase | null>>;
  setFixedGroupId: Dispatch<SetStateAction<string | null>>;
  setGroupSession: Dispatch<SetStateAction<number>>;
  setGroupOpen: Dispatch<SetStateAction<boolean>>;
  setManualSlotKey: Dispatch<SetStateAction<string | null>>;
  setManualOpen: Dispatch<SetStateAction<boolean>>;
}) {
  const canShowManualPlacementMenu = stage
    ? canShowManualPlacementTargetMenu(stage, schematicQuery.data?.cases)
    : false;
  const manualPlacementMenuItems = useMemo(() => {
    if (!stage || !schematicQuery.isSuccess || !canShowManualPlacementMenu) {
      return [];
    }
    const cases = schematicQuery.data?.cases ?? [];
    if (stage.formatKind === 'Groups') {
      return listGroupManualPlacementMenuItems(
        cases,
        (name) => t('place.group', { name }),
        {
          excessSuffix: t('groupPlacement.excessShort'),
          ariaTeamsOnCapacity: (group, occupied, capacity) =>
            t('groupPlacement.menuAriaTeamsOnCapacity', {
              group,
              occupied,
              capacity,
            }),
        },
      );
    }
    if (stage.formatKind === 'Cup' || stage.formatKind === 'Swiss') {
      const formatKind = stage.formatKind;
      const cupItems = listManualPlacementMenuItemsForFormat(
        cases,
        data.stages,
        data.participants.entries,
        {
          free: t('manualPlacement.placeFreeShort'),
          occupiedPrimary: (placeLabel) =>
            t('manualPlacement.placeOccupiedShort', { place: placeLabel }),
          occupiedAria: (placeLabel, teamName) =>
            t('manualPlacement.placeOccupiedAria', {
              place: placeLabel,
              team: teamName,
            }),
        },
        { formatKind },
      );
      const entryById = new Map(
        data.participants.entries.map((row) => [row.entryId, row]),
      );
      return cupItems.map((item) => {
        const cupPlace = listManualPlacesForFormat(cases, data.stages, {
          formatKind,
        }).find((row) => row.slotKey === item.slotKey);
        const entryId = cupPlace?.entryId;
        const entry = entryId ? entryById.get(entryId) : undefined;
        if (!entry) {
          return item;
        }
        const teamName =
          entry.displayName?.trim() || entry.shortName?.trim() || item.label;
        return {
          ...item,
          secondary: (
            <span className="ds-dropdown-button__item-secondary-team">
              <TeamCrest
                name={teamName}
                logoMediaId={entry.logoMediaId}
                primaryColor={entry.primaryColor}
                size="xs"
              />
              <span>{teamName}</span>
            </span>
          ),
        };
      });
    }
    return [];
  }, [
    canShowManualPlacementMenu,
    data.participants.entries,
    data.stages,
    schematicQuery.data?.cases,
    schematicQuery.isSuccess,
    stage,
    t,
  ]);

  const onManualPlacementTargetSelect = (value: string) => {
    if (value.startsWith('group:')) {
      const nextGroupId = value.slice('group:'.length);
      setGroupPlace(null);
      setFixedGroupId(nextGroupId);
      setGroupSession((current) => current + 1);
      setGroupOpen(true);
      return;
    }
    if (value.startsWith('cup:')) {
      setManualSlotKey(value.slice('cup:'.length));
      setManualOpen(true);
    }
  };

  return {
    canShowManualPlacementMenu,
    manualPlacementMenuItems,
    onManualPlacementTargetSelect,
  };
}
