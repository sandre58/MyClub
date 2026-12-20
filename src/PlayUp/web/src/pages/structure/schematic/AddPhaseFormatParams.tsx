import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { Field } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import { SwitchPanel } from '@myclub/design-system';
import { ToggleButtonGroup } from '@myclub/design-system';
import { matchGenerationFormatLabel } from '../../../i18n/enumLabels';
import type { MatchGenerationFormat } from '../../../types';
import {
  groupLetter,
  resizeGroupCapacities,
} from '../composition/groupCapacities';
import type { SkeletonFormState } from './structureSkeletonForm';
import { CupTreeFormatParams } from './CupTreeFormatParams';

type Props = {
  state: SkeletonFormState;
  onChange: (next: SkeletonFormState) => void;
  competitionMaximumTeams?: number | null;
};

/**
 * Type-specific birth params for AddPhaseDialog (flat flow, DS controls only).
 * Championship MatchdayCount is not part of StructureIntent (skeleton seed is internal).
 */
export function AddPhaseFormatParams({
  state,
  onChange,
  competitionMaximumTeams = null,
}: Props) {
  const { t } = useTranslation('structure');
  const groupsId = useId();
  const placesId = useId();
  const swissId = useId();
  const swissTeamsId = useId();

  const set = <K extends keyof SkeletonFormState>(
    key: K,
    value: SkeletonFormState[K],
  ) => onChange({ ...state, [key]: value });

  const matchGeneration = (
    <Field label={t('structure.matchGenerationFormat')}>
      <ToggleButtonGroup
        aria-label={t('structure.matchGenerationFormat')}
        value={state.matchGenerationFormat}
        onChange={(value) =>
          set('matchGenerationFormat', value as MatchGenerationFormat)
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

  switch (state.format) {
    case 'Championship':
      return matchGeneration;

    case 'Groups':
      return (
        <>
          <div className="ds-form--inline">
            <Field
              label={t('structure.groupCount')}
              htmlFor={groupsId}
              required
            >
              <InputNumber
                id={groupsId}
                min={2}
                value={state.groupCount}
                onChange={(value) => {
                  const groupCount = value ?? 2;
                  onChange({
                    ...state,
                    groupCount,
                    groupCapacities: resizeGroupCapacities(
                      groupCount,
                      state.groupCapacities,
                      state.participantsPerGroup,
                    ),
                  });
                }}
              />
            </Field>
            {state.heterogeneousGroupSizes ? null : (
              <Field
                label={t('structure.participantsPerGroup')}
                htmlFor={placesId}
                required
              >
                <InputNumber
                  id={placesId}
                  min={2}
                  value={state.participantsPerGroup}
                  onChange={(value) => {
                    const participantsPerGroup = value ?? 2;
                    onChange({
                      ...state,
                      participantsPerGroup,
                      groupCapacities: resizeGroupCapacities(
                        state.groupCount,
                        [],
                        participantsPerGroup,
                      ),
                    });
                  }}
                />
              </Field>
            )}
          </div>
          <SwitchPanel
            title={t('structure.heterogeneousGroupSizes')}
            description={t('structure.heterogeneousGroupSizesHint')}
            checked={state.heterogeneousGroupSizes}
            onChange={(checked) => {
              if (checked) {
                onChange({
                  ...state,
                  heterogeneousGroupSizes: true,
                  groupCapacities: resizeGroupCapacities(
                    state.groupCount,
                    state.groupCapacities,
                    state.participantsPerGroup,
                  ),
                });
                return;
              }
              const first =
                state.groupCapacities[0] ?? state.participantsPerGroup;
              onChange({
                ...state,
                heterogeneousGroupSizes: false,
                participantsPerGroup: Math.max(2, first),
                groupCapacities: resizeGroupCapacities(
                  state.groupCount,
                  [],
                  Math.max(2, first),
                ),
              });
            }}
            switchLabel={t('structure.heterogeneousGroupSizes')}
          />
          {state.heterogeneousGroupSizes ? (
            <div className="ds-form--inline">
              {resizeGroupCapacities(
                state.groupCount,
                state.groupCapacities,
                state.participantsPerGroup,
              ).map((capacity, index) => {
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
          ) : null}
          {matchGeneration}
        </>
      );

    case 'Cup':
      return (
        <CupTreeFormatParams
          state={state}
          onChange={onChange}
          competitionMaximumTeams={competitionMaximumTeams}
        />
      );

    case 'Swiss':
      return (
        <>
          <div className="ds-form--inline">
            <Field
              label={t('structure.swissTeamCount')}
              htmlFor={swissTeamsId}
              required
              message={t('structure.swissTeamCountHint')}
            >
              <InputNumber
                id={swissTeamsId}
                min={2}
                max={competitionMaximumTeams ?? undefined}
                value={state.swissTeamCount}
                onChange={(value) => set('swissTeamCount', value ?? 2)}
              />
            </Field>
            <Field
              label={t('structure.swissRoundCount')}
              htmlFor={swissId}
              required
              message={t('structure.swissRoundHint')}
            >
              <InputNumber
                id={swissId}
                min={1}
                value={state.swissRoundCount}
                onChange={(value) => set('swissRoundCount', value ?? 1)}
              />
            </Field>
          </div>
        </>
      );

    default:
      return null;
  }
}
