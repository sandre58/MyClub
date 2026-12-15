import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { Field } from '../../../design-system/components/Field';
import { InputNumber } from '../../../design-system/components/InputNumber';
import { ToggleButtonGroup } from '../../../design-system/components/ToggleButtonGroup';
import { matchGenerationFormatLabel } from '../../../i18n/enumLabels';
import type { MatchGenerationFormat } from '../../../types';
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
                onChange={(value) => set('groupCount', value ?? 2)}
              />
            </Field>
            <Field
              label={t('structure.participantsPerGroup')}
              htmlFor={placesId}
              required
            >
              <InputNumber
                id={placesId}
                min={2}
                value={state.participantsPerGroup}
                onChange={(value) => set('participantsPerGroup', value ?? 2)}
              />
            </Field>
          </div>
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
