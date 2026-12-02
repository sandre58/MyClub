import { useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ChoiceTile } from '../../../design-system/components/ChoiceTile';
import { Field } from '../../../design-system/components/Field';
import { InputNumber } from '../../../design-system/components/InputNumber';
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
    onChange({
      ...state,
      firstRoundConfrontations: confrontations,
      ...syncRoundCount(state, confrontations, preserveRound),
    });
  };

  return (
    <>
      <Field
        label={t('cupShape.firstRoundConfrontations')}
        required
        message={
          lockFirstRound
            ? t('cupShape.firstRoundLockedHint')
            : t('cupShape.firstRoundConfrontationsHint', {
                min: MIN_FIRST_ROUND_CONFRONTATIONS,
                max: MAX_FIRST_ROUND_CONFRONTATIONS,
              })
        }
      >
        <div
          className="structure-add-phase__bracket-tiles"
          role="radiogroup"
          aria-label={t('cupShape.firstRoundConfrontations')}
        >
          {CUP_FIRST_ROUND_QUICK_TILES.map((count) => (
            <ChoiceTile
              key={count}
              role="radio"
              label={t('cupShape.confrontationsTile', { count })}
              description={t('cupShape.teamsFromConfrontations', {
                teams: count * 2,
              })}
              layout="inline"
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
          <ChoiceTile
            role="radio"
            label={t('cupShape.customTile')}
            layout="inline"
            selected={
              customActive ||
              !isQuickFirstRoundConfrontations(state.firstRoundConfrontations)
            }
            disabled={lockFirstRound}
            onChange={(selected) => {
              if (!selected || lockFirstRound) return;
              setCustomActive(true);
            }}
          />
        </div>
        {customActive && !lockFirstRound ? (
          <div className="structure-cup-shape__custom-input">
            <InputNumber
              id={customInputId}
              min={MIN_FIRST_ROUND_CONFRONTATIONS}
              max={MAX_FIRST_ROUND_CONFRONTATIONS}
              value={state.firstRoundConfrontations}
              onChange={(value) => {
                const confrontations = value ?? state.firstRoundConfrontations;
                pickConfrontations(confrontations, true);
              }}
            />
          </div>
        ) : null}
      </Field>

      <Field label={t('cupShape.roundCount')} required>
        <div
          className="structure-add-phase__bracket-tiles"
          role="radiogroup"
          aria-label={t('cupShape.roundCount')}
        >
          {roundTileValues.map((count) => (
            <ChoiceTile
              key={count}
              role="radio"
              label={String(count)}
              layout="inline"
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

      <p className="structure-qualification__field-hint" role="status">
        {structureHint}
      </p>

      <Field label={t('cupShape.thirdPlace')}>
        <ChoiceTile
          label={t('cupShape.thirdPlace')}
          description={t('cupShape.thirdPlaceHint')}
          layout="inline"
          selected={state.thirdPlace}
          disabled={!thirdPlaceAvailable}
          unavailable={!thirdPlaceAvailable}
          onChange={(selected) => {
            if (!thirdPlaceAvailable) return;
            onChange({ ...state, thirdPlace: selected });
          }}
        />
      </Field>
    </>
  );
}
