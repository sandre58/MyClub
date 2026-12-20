import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import { Switch } from '@myclub/design-system';
import { ToggleButtonGroup } from '@myclub/design-system';
import { matchGenerationFormatLabel } from '../../../i18n/enumLabels';
import type { MatchGenerationFormat } from '../../../types';
import {
  groupLetter,
  hasSignificantGroupCapacitySpread,
  maxGroupCountForTeamInput,
  minGroupCapacity,
  maxGroupCapacity,
  sumGroupCapacities,
  MINIMUM_GROUP_INPUT_TEAMS,
} from '../composition/groupCapacities';
import { GroupMiniSchematicCard } from './GroupMiniSchematicCard';
import {
  applyAutomaticGroupDistribution,
  applyCustomizeGroupDistribution,
  applyGroupCount,
  applyGroupInputTeamCount,
  applyManualGroupCapacity,
  skeletonGroupCapacities,
  type SkeletonFormState,
} from './structureSkeletonForm';

type Props = {
  state: SkeletonFormState;
  onChange: (next: SkeletonFormState) => void;
  competitionMaximumTeams?: number | null;
};

export function GroupsStageFormatSection({
  state,
  onChange,
  competitionMaximumTeams = null,
}: Props) {
  const { t } = useTranslation('structure');
  const teamsId = useId();
  const groupsId = useId();
  const customizeId = useId();
  const capacities = skeletonGroupCapacities(state);
  const definedTotal = sumGroupCapacities(capacities) ?? 0;
  const maxGroups = maxGroupCountForTeamInput(state.groupInputTeamCount);
  const customize = state.customizeGroupDistribution;
  const sumMatchesTarget = definedTotal === state.groupInputTeamCount;
  const showMismatchAlert = customize && !sumMatchesTarget;
  const showSpreadWarning =
    customize &&
    sumMatchesTarget &&
    hasSignificantGroupCapacitySpread(capacities);
  const minCapacity = minGroupCapacity(capacities);
  const maxCapacity = maxGroupCapacity(capacities);

  const autoDistributeButton = (
    <button
      type="button"
      className="ds-btn ds-btn--secondary ds-btn--sm"
      onClick={() => onChange(applyAutomaticGroupDistribution(state))}
    >
      {t('structure.distributeAutomatically')}
    </button>
  );

  const matchGeneration = (
    <Field label={t('structure.matchGenerationFormat')}>
      <ToggleButtonGroup
        aria-label={t('structure.matchGenerationFormat')}
        value={state.matchGenerationFormat}
        onChange={(value) =>
          onChange({
            ...state,
            matchGenerationFormat: value as MatchGenerationFormat,
          })
        }
        options={[
          {
            value: 'SingleRoundRobin',
            label: matchGenerationFormatLabel('SingleRoundRobin'),
          },
          {
            value: 'DoubleRoundRobin',
            label: matchGenerationFormatLabel('DoubleRoundRobin'),
          },
        ]}
      />
    </Field>
  );

  return (
    <>
      <div className="ds-form--inline">
        <Field label={t('structure.swissTeamCount')} htmlFor={teamsId} required>
          <InputNumber
            id={teamsId}
            min={MINIMUM_GROUP_INPUT_TEAMS}
            max={competitionMaximumTeams ?? undefined}
            value={state.groupInputTeamCount}
            onChange={(value) =>
              onChange(
                applyGroupInputTeamCount(
                  state,
                  value ?? MINIMUM_GROUP_INPUT_TEAMS,
                ),
              )
            }
          />
        </Field>
        <Field label={t('structure.groupCount')} htmlFor={groupsId} required>
          <InputNumber
            id={groupsId}
            min={2}
            max={maxGroups}
            value={state.groupCount}
            onChange={(value) => onChange(applyGroupCount(state, value ?? 2))}
          />
        </Field>
      </div>

      <section
        className="structure-groups-distribution ds-switch-panel"
        data-enabled={customize ? 'true' : 'false'}
        aria-labelledby={customizeId}
      >
        <header className="ds-switch-panel__head">
          <div className="ds-switch-panel__copy">
            <h4 id={customizeId} className="ds-switch-panel__title">
              {t('structure.customizeGroupDistribution')}
            </h4>
            <p className="ds-switch-panel__description">
              {t('structure.customizeGroupDistributionHint')}
            </p>
          </div>
          <Switch
            checked={customize}
            onChange={(checked) =>
              onChange(applyCustomizeGroupDistribution(state, checked))
            }
            label={t('structure.customizeGroupDistribution')}
          />
        </header>

        <div className="structure-groups-distribution__body">
          {customize && !sumMatchesTarget ? (
            <p className="structure-groups-distribution__sum structure-groups-distribution__sum--danger">
              {t('structure.groupCapacitySum', {
                defined: definedTotal,
                target: state.groupInputTeamCount,
              })}
            </p>
          ) : null}

          <div
            className="structure-groups-distribution__grid"
            role="list"
            aria-label={t('structure.groupDistributionPreview')}
          >
            {capacities.map((capacity, index) => {
              const name = groupLetter(index);
              return (
                <div key={name} role="listitem">
                  <GroupMiniSchematicCard
                    name={name}
                    capacity={capacity}
                    customize={customize}
                    onCapacityChange={(value) =>
                      onChange(applyManualGroupCapacity(state, index, value))
                    }
                  />
                </div>
              );
            })}
          </div>
        </div>
      </section>

      {showMismatchAlert ? (
        <Alert tone="danger" role="alert">
          <div className="structure-groups-distribution__alert">
            <p>
              {t('structure.groupCapacityTotalMismatch', {
                defined: definedTotal,
                target: state.groupInputTeamCount,
              })}
            </p>
            {autoDistributeButton}
          </div>
        </Alert>
      ) : null}

      {showSpreadWarning && minCapacity != null && maxCapacity != null ? (
        <Alert tone="warning" role="status">
          <div className="structure-groups-distribution__alert">
            <p>
              {t('structure.groupCapacitySpreadWarning', {
                min: minCapacity,
                max: maxCapacity,
              })}
            </p>
            {autoDistributeButton}
          </div>
        </Alert>
      ) : null}

      {matchGeneration}
    </>
  );
}
