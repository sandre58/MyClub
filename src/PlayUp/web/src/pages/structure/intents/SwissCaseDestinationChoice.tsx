// -----------------------------------------------------------------------
// Swiss destination — entries (form) or one precise case S1..SN.
// Shared by qualification and progression. Cup and Groups keep their maps.
// -----------------------------------------------------------------------

import { useId, type ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import { ChoiceTile } from '@myclub/design-system';
import { ChoiceTileGroup } from '@myclub/design-system';
import { Select } from '@myclub/design-system';
import { Tooltip } from '@myclub/design-system';
import { ToastToneIcon } from '@myclub/design-system';
import {
  CupFormatIcon,
  ListPlusIcon,
  StructureIcon,
} from '../../../playup-ui/icons/contentIcons';
import type { StageSchematic } from '../../../types';
import { listSwissCaseChoices } from '../../../model/structure/draw/structurePlaceLabel';
import {
  fillEmptyPlaceSlotKeys,
  resizeDestinationSlotKeys,
} from '../../../model/structure/intents/structurePlaceMapping';
import type { StructureStageHubSummary } from '../../../types';
import {
  isSwissDestinationGrainSwitchLocked,
  type SortiesDestinationFields,
  type SwissDestinationGrain,
} from '../../../model/structure/intents/structureSortiesDestination';

export type SwissDestinationRow = {
  key: string;
  label: string;
};

type SwissCaseDestinationChoiceProps = {
  grain: SwissDestinationGrain;
  onGrain: (grain: SwissDestinationGrain) => void;
  openingSwissGrain?: SwissDestinationGrain | null;
  sourceStageId?: string;
  destinationHub?: StructureStageHubSummary | null;
  destinationDraft?: SortiesDestinationFields;
  rows: readonly SwissDestinationRow[];
  slotKeys: readonly string[];
  onSlotKeys: (keys: string[]) => void;
  loading: boolean;
  schematic: StageSchematic | null | undefined;
  /** Shared Place-map copy already used by Cup and Groups. */
  copy: 'qualification' | 'progression';
};

function wrapTile(node: ReactElement, locked: boolean, tooltip: string | null) {
  if (!locked || !tooltip) return node;
  return <Tooltip content={tooltip}>{node}</Tooltip>;
}

export function SwissCaseDestinationChoice({
  grain,
  onGrain,
  openingSwissGrain = null,
  sourceStageId = '',
  destinationHub,
  destinationDraft,
  rows,
  slotKeys,
  onSlotKeys,
  loading,
  schematic,
  copy,
}: SwissCaseDestinationChoiceProps) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const { t: tErrors } = useTranslation('errors');
  const fillHintId = useId();
  const kept = new Set(
    slotKeys.map((key) => key.trim()).filter((key) => key.length > 0),
  );
  const choices = listSwissCaseChoices(schematic, t, kept);
  const keys = resizeDestinationSlotKeys([...slotKeys], rows.length);
  const enabledIds = choices
    .filter((choice) => !choice.disabled)
    .map((choice) => choice.slotKey);
  const grainSwitchLocked =
    destinationDraft != null
      ? isSwissDestinationGrainSwitchLocked(
          openingSwissGrain,
          destinationDraft,
          destinationHub,
          sourceStageId,
        )
      : false;
  const grainLockMessage = grainSwitchLocked
    ? tErrors('Stage.SwissResolvedDestinationLocked')
    : null;
  const copyPrefix = copy;

  const populationTile = (
    <ChoiceTile
      role="radio"
      label={t(`${copyPrefix}.kindPopulation`)}
      description={t(`${copyPrefix}.kindPopulationHint`)}
      leading={<StructureIcon size="sm" />}
      selected={grain === 'form'}
      disabled={grainSwitchLocked && grain !== 'form'}
      onChange={(selected) => {
        if (!selected || grainSwitchLocked) return;
        onGrain('form');
      }}
    />
  );

  const placeTile = (
    <ChoiceTile
      role="radio"
      label={t(`${copyPrefix}.kindPlace`)}
      description={t(`${copyPrefix}.kindPlaceHint`)}
      leading={<CupFormatIcon size="sm" />}
      selected={grain === 'case'}
      disabled={grainSwitchLocked && grain !== 'case'}
      onChange={(selected) => {
        if (!selected || grainSwitchLocked) return;
        onGrain('case');
      }}
    />
  );

  return (
    <>
      <ChoiceTileGroup
        className="structure-qualification__scope-tiles"
        data-count="2"
        aria-label={t(`${copyPrefix}.destinationKind`)}
      >
        {wrapTile(
          populationTile,
          grainSwitchLocked && grain !== 'form',
          grainLockMessage,
        )}
        {wrapTile(
          placeTile,
          grainSwitchLocked && grain !== 'case',
          grainLockMessage,
        )}
      </ChoiceTileGroup>
      {grain !== 'case' ? null : loading ? (
        <ul
          className="structure-qualification__place-map structure-qualification__place-map--skeleton"
          aria-busy="true"
          aria-label={tCommon('loading')}
        >
          {Array.from({ length: Math.max(rows.length, 3) }).map((_, index) => (
            <li key={`swiss-skel-${index}`} aria-hidden="true">
              <span className="structure-qualification__place-map-skel-label" />
              <span className="structure-qualification__place-map-skel-control" />
            </li>
          ))}
        </ul>
      ) : choices.length === 0 ? (
        <p className="structure-qualification__field-hint" role="status">
          {t('swissDestination.emptyCases')}
        </p>
      ) : rows.length === 0 ? (
        <p className="structure-qualification__field-hint" role="status">
          {t(`${copy}.placeMapEmptySelection`)}
        </p>
      ) : (
        <div className="structure-qualification__place-map-block">
          <div className="structure-qualification__place-map-toolbar">
            <p className="structure-qualification__place-map-heading">
              {t(`${copy}.placeMapHeading`)}
            </p>
            <span className="structure-qualification__place-fill">
              <span id={fillHintId} className="ds-visually-hidden">
                {t(`${copy}.placeFillHint`)}
              </span>
              <Tooltip content={t(`${copy}.placeFillHint`)}>
                <button
                  type="button"
                  className="ds-btn ds-btn--ghost"
                  aria-describedby={fillHintId}
                  disabled={(() => {
                    const emptyCount = keys.filter((key) => !key.trim()).length;
                    if (emptyCount === 0 || enabledIds.length === 0)
                      return true;
                    const used = new Set(
                      keys
                        .map((key) => key.trim())
                        .filter((key) => key.length > 0),
                    );
                    return !enabledIds.some((id) => !used.has(id));
                  })()}
                  onClick={() =>
                    onSlotKeys(fillEmptyPlaceSlotKeys(keys, enabledIds))
                  }
                >
                  <ListPlusIcon size="sm" />
                  {t(`${copy}.placeFillEmpties`)}
                </button>
              </Tooltip>
            </span>
          </div>
          <ul
            className="structure-qualification__place-map ds-scroll-safe"
            aria-label={t(`${copy}.placeMapAria`)}
          >
            {rows.map((row, index) => {
              const selected = keys[index]?.trim() || null;
              const rowInvalid = !selected;
              const rowId = `swiss-place-${row.key}-${index}`;
              return (
                <li key={row.key} data-invalid={rowInvalid ? 'true' : 'false'}>
                  <label
                    className="structure-qualification__place-map-label"
                    htmlFor={rowId}
                  >
                    {row.label}
                  </label>
                  <div className="structure-qualification__place-map-control">
                    <Select
                      id={rowId}
                      options={choices.map((choice) => {
                        const taken = keys.some(
                          (key, other) =>
                            other !== index && key.trim() === choice.slotKey,
                        );
                        const reason =
                          choice.disabledReason === 'manual'
                            ? t('swissDestination.slotManual')
                            : choice.disabledReason === 'fed'
                              ? t('swissDestination.slotFed')
                              : null;
                        return {
                          value: choice.slotKey,
                          label: reason
                            ? `${choice.label} — ${reason}`
                            : choice.label,
                          disabled: choice.disabled || taken,
                        };
                      })}
                      value={selected}
                      invalid={rowInvalid}
                      placeholder={t(`${copy}.placeSlotPlaceholder`)}
                      allowClear
                      aria-label={t(`${copy}.placeMapRowAria`, {
                        source: row.label,
                      })}
                      onChange={(value) => {
                        const next = keys.slice();
                        next[index] = value?.trim() ?? '';
                        onSlotKeys(next);
                      }}
                    />
                    {rowInvalid ? (
                      <span
                        className="structure-qualification__place-map-error"
                        aria-hidden="true"
                      >
                        <ToastToneIcon tone="attention" size="sm" />
                      </span>
                    ) : null}
                  </div>
                </li>
              );
            })}
          </ul>
        </div>
      )}
    </>
  );
}
