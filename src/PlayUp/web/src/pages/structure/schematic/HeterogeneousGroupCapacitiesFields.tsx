import { useTranslation } from 'react-i18next';
import { Alert } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import {
  balancedGroupCapacities,
  canBalanceGroupCapacities,
  groupLetter,
  hasSignificantGroupCapacitySpread,
  isGroupCapacityBalanced,
  maxGroupCapacity,
  minGroupCapacity,
  resizeGroupCapacities,
  sumGroupCapacities,
} from '../composition/groupCapacities';
import type { SkeletonFormState } from './structureSkeletonForm';

type Props = {
  state: SkeletonFormState;
  onChange: (next: SkeletonFormState) => void;
};

export function HeterogeneousGroupCapacitiesFields({ state, onChange }: Props) {
  const { t } = useTranslation('structure');
  const capacities = resizeGroupCapacities(
    state.groupCount,
    state.groupCapacities,
    state.participantsPerGroup,
  );
  const totalTeams = sumGroupCapacities(capacities) ?? 0;
  const showDistribute =
    canBalanceGroupCapacities(totalTeams, state.groupCount) &&
    !isGroupCapacityBalanced(capacities);
  const showSpreadWarning = hasSignificantGroupCapacitySpread(capacities);
  const minCapacity = minGroupCapacity(capacities);
  const maxCapacity = maxGroupCapacity(capacities);

  function applyBalancedDistribution() {
    const next = balancedGroupCapacities(totalTeams, state.groupCount);
    if (next == null) {
      return;
    }
    onChange({ ...state, groupCapacities: next });
  }

  return (
    <>
      {showDistribute ? (
        <div>
          <button
            type="button"
            className="ds-btn ds-btn--secondary ds-btn--sm"
            onClick={applyBalancedDistribution}
          >
            {t('structure.distributeGroupCapacitiesEvenly')}
          </button>
        </div>
      ) : null}
      <div className="ds-form--inline">
        {capacities.map((capacity, index) => {
          const name = groupLetter(index);
          return (
            <Field
              key={name}
              label={t('structure.groupCapacity', { name })}
              required
            >
              <InputNumber
                min={2}
                value={capacity}
                aria-label={t('structure.groupCapacity', { name })}
                onChange={(value) => {
                  const next = resizeGroupCapacities(
                    state.groupCount,
                    state.groupCapacities,
                    state.participantsPerGroup,
                  );
                  next[index] = value ?? 2;
                  onChange({ ...state, groupCapacities: next });
                }}
              />
            </Field>
          );
        })}
      </div>
      {showSpreadWarning && minCapacity != null && maxCapacity != null ? (
        <Alert tone="warning" role="status">
          {t('structure.groupCapacitySpreadWarning', {
            min: minCapacity,
            max: maxCapacity,
          })}
        </Alert>
      ) : null}
    </>
  );
}
