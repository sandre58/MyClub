import { useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ChoiceTile } from '../../../design-system/components/ChoiceTile';
import { CheckIcon } from '../../../design-system/icons/contentIcons';
import { Field } from '../../../design-system/components/Field';
import { InputNumber } from '../../../design-system/components/InputNumber';
import { SwitchPanel } from '../../../design-system/components/SwitchPanel';
import type { SkeletonFormState } from './structureSkeletonForm';
import {
  CUP_FIRST_ROUND_QUICK_TILES,
  cupRoundCountOptions,
  cupRoundPreviewChain,
  firstRoundTeamCount,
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
}: Props) {
  const { t } = useTranslation('structure');
  const customInputId = useId();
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
  const teams = firstRoundTeamCount(state.firstRoundConfrontations);

  const structureHint = t('cupShape.structureHint', {
    teams,
    confrontations: state.firstRoundConfrontations,
    roundCount: state.cupRoundCount,
    chain: preview.join(' → '),
    thirdPlaceSuffix: state.thirdPlace
      ? t('cupShape.structureHintThirdPlace')
      : t('cupShape.structureHintNoThirdPlace'),
  });

  const pickConfrontations = (
    confrontations: number,
    preserveRound: boolean,
  ) => {
    const clamped = clampConfrontations(confrontations);
    onChange({
      ...state,
      firstRoundConfrontations: clamped,
      ...syncRoundCount(state, clamped, preserveRound),
    });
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
              label={t('cupShape.confrontationsTileWithTeams', {
                count,
                teams: count * 2,
              })}
              selected={
                state.firstRoundConfrontations === count && !customActive
              }
              disabled={lockFirstRound}
              onChange={(selected) => {
                if (!selected || lockFirstRound) return;
                setCustomActive(false);
                pickConfrontations(count, true);
              }}
            />
          ))}
          <div
            role="radio"
            aria-checked={customSelected}
            aria-label={t('cupShape.customTile')}
            aria-disabled={lockFirstRound || undefined}
            tabIndex={lockFirstRound ? undefined : 0}
            className="ds-choice-tile ds-choice-tile--inline structure-cup-shape__custom-tile"
            data-selected={customSelected ? 'true' : 'false'}
            data-disabled={lockFirstRound ? 'true' : 'false'}
            onClick={() => {
              if (lockFirstRound) return;
              setCustomActive(true);
            }}
            onKeyDown={(event) => {
              if (lockFirstRound) return;
              if (event.key === ' ' || event.key === 'Enter') {
                event.preventDefault();
                setCustomActive(true);
              }
            }}
          >
            <span className="ds-choice-tile__label">
              {customSelected ? (
                <InputNumber
                  id={customInputId}
                  min={MIN_FIRST_ROUND_CONFRONTATIONS}
                  max={MAX_FIRST_ROUND_CONFRONTATIONS}
                  value={state.firstRoundConfrontations}
                  disabled={lockFirstRound}
                  aria-label={t('cupShape.customTile')}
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
              ) : (
                <span className="ds-choice-tile__title">
                  {t('cupShape.customTile')}
                </span>
              )}
            </span>
            <span
              className="ds-choice-tile__check"
              data-reserved={customSelected ? undefined : 'true'}
              aria-hidden="true"
            >
              {customSelected ? <CheckIcon size="sm" /> : null}
            </span>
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

      <p className="structure-qualification__field-hint" role="status">
        {structureHint}
      </p>
    </>
  );
}
