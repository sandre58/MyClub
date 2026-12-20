import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert } from '@myclub/design-system';
import { Chip } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import { SwitchPanel } from '@myclub/design-system';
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
} from '../composition/groupCapacities';
import {
  applyAutoDistributeGroups,
  applyAutomaticGroupDistribution,
  applyGroupCount,
  applyGroupInputTeamCount,
  applyManualGroupCapacity,
  skeletonGroupCapacities,
  skeletonStepValid,
  type SkeletonFormState,
} from './structureSkeletonForm';
import { MINIMUM_GROUP_INPUT_TEAMS } from '../composition/groupCapacities';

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
  const capacities = skeletonGroupCapacities(state);
  const definedTotal = sumGroupCapacities(capacities) ?? 0;
  const maxGroups = maxGroupCountForTeamInput(state.groupInputTeamCount);
  const sumMatchesTarget = definedTotal === state.groupInputTeamCount;
  const showMismatchAlert = !state.autoDistributeGroups && !sumMatchesTarget;
  const showSpreadWarning =
    !state.autoDistributeGroups &&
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
        <Field
          label={t('structure.groupInputTeamCount')}
          htmlFor={teamsId}
          required
        >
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

      <SwitchPanel
        title={t('structure.autoDistributeGroups')}
        description={t('structure.autoDistributeGroupsHint')}
        checked={state.autoDistributeGroups}
        onChange={(checked) =>
          onChange(applyAutoDistributeGroups(state, checked))
        }
        switchLabel={t('structure.autoDistributeGroups')}
      />

      <div className="structure-groups-distribution ds-panel">
        <div className="structure-groups-distribution__header">
          <p className="structure-groups-distribution__summary">
            {t('structure.groupDistributionSummary', {
              teams: state.groupInputTeamCount,
              groups: state.groupCount,
            })}
          </p>
          {!state.autoDistributeGroups ? (
            <p
              className={
                sumMatchesTarget
                  ? 'structure-groups-distribution__sum structure-groups-distribution__sum--ok'
                  : 'structure-groups-distribution__sum structure-groups-distribution__sum--danger'
              }
            >
              {t('structure.groupCapacitySum', {
                defined: definedTotal,
                target: state.groupInputTeamCount,
              })}
            </p>
          ) : null}
        </div>

        {state.autoDistributeGroups ? (
          <div
            className="structure-groups-distribution__chips"
            role="list"
            aria-label={t('structure.groupDistributionPreview')}
          >
            {capacities.map((capacity, index) => {
              const name = groupLetter(index);
              return (
                <Chip key={name} tone="soft" role="listitem">
                  {t('structure.groupCapacityChip', { name, count: capacity })}
                </Chip>
              );
            })}
          </div>
        ) : (
          <div className="structure-groups-distribution__grid">
            {capacities.map((capacity, index) => {
              const name = groupLetter(index);
              return (
                <Field
                  key={name}
                  label={t('structure.groupCapacityShort', { name })}
                  required
                >
                  <InputNumber
                    min={2}
                    value={capacity}
                    aria-label={t('structure.groupCapacityShort', { name })}
                    onChange={(value) =>
                      onChange(
                        applyManualGroupCapacity(state, index, value ?? 2),
                      )
                    }
                  />
                </Field>
              );
            })}
          </div>
        )}
      </div>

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
      <span className="visually-hidden" aria-live="polite">
        {skeletonStepValid(state)
          ? t('structure.groupDistributionValid')
          : t('structure.groupDistributionInvalid')}
      </span>
    </>
  );
}
