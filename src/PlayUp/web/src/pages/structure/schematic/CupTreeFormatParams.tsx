import { useCallback, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ChoiceTile } from '../../../design-system/components/ChoiceTile';
import { Field } from '../../../design-system/components/Field';
import { InputNumber } from '../../../design-system/components/InputNumber';
import { SwitchPanel } from '../../../design-system/components/SwitchPanel';
import type { SkeletonFormState } from './structureSkeletonForm';
import {
  CUP_FIRST_ROUND_QUICK_TILES,
  cupRoundCountOptions,
  cupRoundPreviewChain,
  isQuickFirstRoundConfrontations,
  MAX_FIRST_ROUND_CONFRONTATIONS,
  MIN_FIRST_ROUND_CONFRONTATIONS,
  thirdPlaceIsAvailable,
} from './cupTreeShapeHelpers';

type Props = {
  state: SkeletonFormState;
  onChange: (next: SkeletonFormState) => void;
  /** First-round confrontations are fixed (cup-shape edit). */
  lockFirstRound?: boolean;
  /** Competition entry rules cap (teams); null when unknown. */
  competitionMaximumTeams?: number | null;
};

function syncRoundCount(
  state: SkeletonFormState,
  confrontations: number,
  preserveRoundCount: boolean,
) {
  const max = cupRoundCountOptions(confrontations).at(-1)!;
  const nextRound = preserveRoundCount
    ? Math.min(Math.max(state.cupRoundCount, 1), max)
    : max;
  const thirdPlace =
    state.thirdPlace && thirdPlaceIsAvailable(confrontations, nextRound);
  return { cupRoundCount: nextRound, thirdPlace };
}

function clampConfrontations(value: number): number {
  return Math.min(
    MAX_FIRST_ROUND_CONFRONTATIONS,
    Math.max(MIN_FIRST_ROUND_CONFRONTATIONS, value),
  );
}

export function CupTreeFormatParams({
  state,
  onChange,
  lockFirstRound = false,
  competitionMaximumTeams = null,
}: Props) {
  const { t } = useTranslation('structure');
  const customInputId = useId();
  const customRadioId = useId();
  const [customActive, setCustomActive] = useState(
    () => !isQuickFirstRoundConfrontations(state.firstRoundConfrontations),
  );

  const preview = cupRoundPreviewChain(
    state.firstRoundConfrontations,
    state.cupRoundCount,
  );
  const thirdPlaceAvailable = thirdPlaceIsAvailable(
    state.firstRoundConfrontations,
    state.cupRoundCount,
  );
  const roundTileValues = cupRoundCountOptions(state.firstRoundConfrontations);

  const structureHint = t('cupShape.structureHint', {
    roundCount: state.cupRoundCount,
    chain: preview.join(' → '),
  });

  const focusCustomInput = useCallback(() => {
    const input = document
      .getElementById(customInputId)
      ?.closest('.ds-input-number')
      ?.querySelector('input');
    (input as HTMLInputElement | undefined)?.focus({ preventScroll: true });
  }, [customInputId]);

  const maxConfrontationsFromEntryRules =
    competitionMaximumTeams != null
      ? Math.min(
          MAX_FIRST_ROUND_CONFRONTATIONS,
          Math.floor(competitionMaximumTeams / 2),
        )
      : MAX_FIRST_ROUND_CONFRONTATIONS;

  const pickConfrontations = (
    confrontations: number,
    preserveRound: boolean,
    focusCustom = false,
  ) => {
    const clamped = clampConfrontations(
      Math.min(confrontations, maxConfrontationsFromEntryRules),
    );
    onChange({
      ...state,
      firstRoundConfrontations: clamped,
      ...syncRoundCount(state, clamped, preserveRound),
    });
    if (focusCustom && !lockFirstRound) {
      queueMicrotask(() => focusCustomInput());
    }
  };

  const customSelected =
    customActive ||
    !isQuickFirstRoundConfrontations(state.firstRoundConfrontations);

  return (
    <>
      <Field
        label={t('cupShape.firstRoundConfrontations')}
        required
        message={
          lockFirstRound ? t('cupShape.firstRoundLockedHint') : undefined
        }
      >
        <div
          className="structure-add-phase__bracket-tiles structure-cup-shape__confrontation-tiles"
          role="radiogroup"
          aria-label={t('cupShape.firstRoundConfrontations')}
        >
          {CUP_FIRST_ROUND_QUICK_TILES.map((count) => (
            <ChoiceTile
              key={count}
              role="radio"
              layout="inline"
              reserveSelectionMark
              label={String(count)}
              aria-label={t('cupShape.confrontationsTileWithTeams', {
                count,
                teams: count * 2,
              })}
              selected={
                state.firstRoundConfrontations === count && !customActive
              }
              disabled={
                lockFirstRound || count > maxConfrontationsFromEntryRules
              }
              description={
                count > maxConfrontationsFromEntryRules
                  ? t('cupShape.exceedsEntryCap', {
                      maxTeams: competitionMaximumTeams,
                    })
                  : t('cupShape.teamsFromConfrontations', {
                      teams: count * 2,
                    })
              }
              onChange={(selected) => {
                if (!selected || lockFirstRound) return;
                setCustomActive(false);
                pickConfrontations(count, true);
              }}
            />
          ))}
          <div
            className="structure-cup-shape__custom-option"
            data-selected={customSelected ? 'true' : 'false'}
            onClick={(event) => {
              if (lockFirstRound) return;
              const target = event.target as HTMLElement;
              if (target.closest('.ds-input-number')) return;
              setCustomActive(true);
              queueMicrotask(() => focusCustomInput());
            }}
          >
            <ChoiceTile
              id={customRadioId}
              role="radio"
              layout="inline"
              reserveSelectionMark
              label={t('cupShape.customTile')}
              selected={customSelected}
              disabled={lockFirstRound}
              onChange={(selected) => {
                if (!selected || lockFirstRound) return;
                setCustomActive(true);
                queueMicrotask(() => focusCustomInput());
              }}
            />
            {customSelected && !lockFirstRound ? (
              <div className="structure-cup-shape__custom-input">
                <InputNumber
                  id={customInputId}
                  min={MIN_FIRST_ROUND_CONFRONTATIONS}
                  max={maxConfrontationsFromEntryRules}
                  value={state.firstRoundConfrontations}
                  disabled={lockFirstRound}
                  aria-labelledby={customRadioId}
                  controlsLayout="split"
                  onChange={(value) => {
                    if (value == null || lockFirstRound) return;
                    pickConfrontations(value, true);
                  }}
                  onBlur={(event) => {
                    const parsed = Number(event.target.value);
                    pickConfrontations(
                      Number.isFinite(parsed)
                        ? parsed
                        : state.firstRoundConfrontations,
                      true,
                    );
                  }}
                />
              </div>
            ) : null}
          </div>
        </div>
      </Field>

      <Field label={t('cupShape.roundCount')} required>
        <div
          className="structure-add-phase__bracket-tiles structure-add-phase__bracket-tiles--cup-rounds"
          role="radiogroup"
          aria-label={t('cupShape.roundCount')}
        >
          {roundTileValues.map((count) => (
            <ChoiceTile
              key={count}
              role="radio"
              label={String(count)}
              layout="inline"
              reserveSelectionMark
              selected={state.cupRoundCount === count}
              onChange={(selected) => {
                if (!selected) return;
                onChange({
                  ...state,
                  cupRoundCount: count,
                  thirdPlace:
                    state.thirdPlace &&
                    thirdPlaceIsAvailable(
                      state.firstRoundConfrontations,
                      count,
                    ),
                });
              }}
            />
          ))}
        </div>
        <p className="structure-qualification__field-hint" role="status">
          {structureHint}
        </p>
      </Field>

      <SwitchPanel
        title={t('cupShape.thirdPlace')}
        description={t('cupShape.thirdPlaceHint')}
        checked={state.thirdPlace && thirdPlaceAvailable}
        disabled={!thirdPlaceAvailable}
        onChange={(checked) => {
          if (!thirdPlaceAvailable) return;
          onChange({ ...state, thirdPlace: checked });
        }}
        switchLabel={t('cupShape.thirdPlace')}
      />
    </>
  );
}
