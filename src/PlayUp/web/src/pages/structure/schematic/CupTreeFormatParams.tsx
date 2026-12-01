import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { ChoiceTile } from '../../../design-system/components/ChoiceTile';
import { Field } from '../../../design-system/components/Field';
import { InputNumber } from '../../../design-system/components/InputNumber';
import { Select } from '../../../design-system/components/Select';
import type { SkeletonFormState } from './structureSkeletonForm';
import {
  cupRoundCountOptions,
  cupRoundPreviewChain,
  defaultCupRoundCount,
  thirdPlaceIsAvailable,
} from './cupTreeShapeHelpers';

const CUP_BRACKET_SIZES = [2, 4, 8, 16, 32, 64] as const;

type Props = {
  state: SkeletonFormState;
  onChange: (next: SkeletonFormState) => void;
  /** Hide legacy mono-round tiles (edit shape on existing tree). */
  hideLegacy?: boolean;
  /** First-round confrontations are fixed (cup-shape edit). */
  lockFirstRound?: boolean;
};

export function CupTreeFormatParams({
  state,
  onChange,
  hideLegacy = false,
  lockFirstRound = false,
}: Props) {
  const { t } = useTranslation('structure');
  const confrontationsId = useId();
  const roundCountId = useId();

  const set = <K extends keyof SkeletonFormState>(
    key: K,
    value: SkeletonFormState[K],
  ) => onChange({ ...state, [key]: value });

  const syncRoundCount = (confrontations: number, roundCount?: number) => {
    const max = defaultCupRoundCount(confrontations);
    const nextRound =
      roundCount != null ? Math.min(Math.max(roundCount, 1), max) : max;
    const thirdPlace =
      state.thirdPlace && thirdPlaceIsAvailable(confrontations, nextRound);
    return { cupRoundCount: nextRound, thirdPlace };
  };

  const roundOptions = cupRoundCountOptions(state.firstRoundConfrontations).map(
    (count) => ({
      value: String(count),
      label: String(count),
    }),
  );

  const preview = cupRoundPreviewChain(
    state.firstRoundConfrontations,
    state.cupRoundCount,
  );

  const showThirdPlace = thirdPlaceIsAvailable(
    state.firstRoundConfrontations,
    state.cupRoundCount,
  );

  const showTree =
    hideLegacy || state.cupBirthMode === 'tree' || lockFirstRound;

  return (
    <>
      {!hideLegacy && !lockFirstRound ? (
        <Field label={t('cupShape.birthMode')} required>
          <div
            className="structure-add-phase__bracket-tiles"
            role="radiogroup"
            aria-label={t('cupShape.birthMode')}
          >
            <ChoiceTile
              label={t('cupShape.modeTree')}
              description={t('cupShape.modeTreeHint')}
              selected={state.cupBirthMode === 'tree'}
              onChange={(selected) => {
                if (!selected) return;
                const confrontations = state.firstRoundConfrontations;
                onChange({
                  ...state,
                  cupBirthMode: 'tree',
                  ...syncRoundCount(confrontations),
                });
              }}
            />
            <ChoiceTile
              label={t('structure.bracketSize')}
              description={t('structure.bracketHint')}
              selected={state.cupBirthMode === 'legacy'}
              onChange={(selected) => {
                if (!selected) return;
                set('cupBirthMode', 'legacy');
              }}
            />
          </div>
        </Field>
      ) : null}

      {showTree ? (
        <>
          <div className="ds-form--inline">
            <Field
              label={t('cupShape.firstRoundConfrontations')}
              htmlFor={confrontationsId}
              required
              message={t('cupShape.firstRoundConfrontationsHint')}
            >
              <InputNumber
                id={confrontationsId}
                min={1}
                max={32}
                value={state.firstRoundConfrontations}
                disabled={lockFirstRound}
                onChange={(value) => {
                  const confrontations = value ?? 8;
                  onChange({
                    ...state,
                    firstRoundConfrontations: confrontations,
                    ...syncRoundCount(confrontations),
                  });
                }}
              />
            </Field>
            <Field
              label={t('cupShape.roundCount')}
              htmlFor={roundCountId}
              required
            >
              <Select
                id={roundCountId}
                value={String(state.cupRoundCount)}
                options={roundOptions}
                onChange={(value) => {
                  const count = Number(value ?? state.cupRoundCount);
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
            </Field>
          </div>
          <p className="structure-qualification__field-hint" role="status">
            {t('cupShape.previewChain', {
              chain: preview.join(' → '),
            })}
          </p>
          {showThirdPlace ? (
            <Field label={t('cupShape.thirdPlace')}>
              <ChoiceTile
                label={t('cupShape.thirdPlace')}
                description={t('cupShape.thirdPlaceHint')}
                layout="inline"
                selected={state.thirdPlace}
                onChange={(selected) => set('thirdPlace', selected)}
              />
            </Field>
          ) : null}
        </>
      ) : (
        <Field label={t('structure.bracketSize')} required>
          <div
            className="structure-add-phase__bracket-tiles"
            role="radiogroup"
            aria-label={t('structure.bracketSize')}
          >
            {CUP_BRACKET_SIZES.map((size) => (
              <ChoiceTile
                key={size}
                label={String(size)}
                layout="inline"
                selected={state.bracketSize === size}
                onChange={(selected) => {
                  if (!selected) return;
                  set('bracketSize', size);
                }}
              />
            ))}
          </div>
        </Field>
      )}
    </>
  );
}
