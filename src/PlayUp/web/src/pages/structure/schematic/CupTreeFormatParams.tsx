import { useCallback, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert } from '@myclub/design-system';
import { ChoiceTile } from '@myclub/design-system';
import { ChoiceTileGroup } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import { SwitchPanel } from '@myclub/design-system';
import { CupMiniSchematicPreview } from './CupMiniSchematicPreview';
import type { SkeletonFormState } from './structureSkeletonForm';
import {
  CUP_FIRST_ROUND_QUICK_TEAM_TILES,
  cupRoundCountOptions,
  firstRoundTeamCount,
  isQuickFirstRoundTeamCount,
  isValidFirstRoundTeamCount,
  MAX_FIRST_ROUND_CONFRONTATIONS,
  maxFirstRoundTeamCount,
  MIN_FIRST_ROUND_TEAM_COUNT,
  teamCountToFirstRoundConfrontations,
  thirdPlaceIsAvailable,
} from '../../../model/structure/schematic/cupTreeShapeHelpers';

type Props = {
  state: SkeletonFormState;
  onChange: (next: SkeletonFormState) => void;
  /** First-round team count is fixed (cup-shape edit). */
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

function clampTeamCount(
  teamCount: number,
  competitionMaximumTeams?: number | null,
): number {
  const max = maxFirstRoundTeamCount(competitionMaximumTeams);
  return Math.min(max, Math.max(MIN_FIRST_ROUND_TEAM_COUNT, teamCount));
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
  const teamCount = firstRoundTeamCount(state.firstRoundConfrontations);
  const [customActive, setCustomActive] = useState(
    () => !isQuickFirstRoundTeamCount(teamCount),
  );
  const [customTeamDraft, setCustomTeamDraft] = useState<number | null>(null);
  const displayTeamCount = customTeamDraft ?? teamCount;

  const thirdPlaceAvailable = thirdPlaceIsAvailable(
    state.firstRoundConfrontations,
    state.cupRoundCount,
  );
  const roundTileValues = cupRoundCountOptions(state.firstRoundConfrontations);
  const maxTeams = maxFirstRoundTeamCount(competitionMaximumTeams);

  const customTeamInvalid =
    customActive && !lockFirstRound && state.cupFirstRoundTeamInputInvalid;

  const focusCustomInput = useCallback(() => {
    const input = document
      .getElementById(customInputId)
      ?.closest('.ds-input-number')
      ?.querySelector('input');
    (input as HTMLInputElement | undefined)?.focus({ preventScroll: true });
  }, [customInputId]);

  const pickTeamCount = (
    nextTeamCount: number,
    preserveRound: boolean,
    focusCustom = false,
  ) => {
    if (nextTeamCount % 2 !== 0) {
      setCustomTeamDraft(nextTeamCount);
      onChange({
        ...state,
        cupFirstRoundTeamInputInvalid: true,
      });
      return;
    }

    const clamped = clampTeamCount(nextTeamCount, competitionMaximumTeams);
    if (!isValidFirstRoundTeamCount(clamped, competitionMaximumTeams)) {
      setCustomTeamDraft(clamped);
      onChange({
        ...state,
        cupFirstRoundTeamInputInvalid: true,
      });
      return;
    }

    setCustomTeamDraft(null);
    const confrontations = teamCountToFirstRoundConfrontations(clamped);
    onChange({
      ...state,
      firstRoundConfrontations: Math.min(
        MAX_FIRST_ROUND_CONFRONTATIONS,
        confrontations,
      ),
      cupFirstRoundTeamInputInvalid: false,
      ...syncRoundCount(state, confrontations, preserveRound),
    });
    if (focusCustom && !lockFirstRound) {
      queueMicrotask(() => focusCustomInput());
    }
  };

  const customSelected = customActive || !isQuickFirstRoundTeamCount(teamCount);

  return (
    <>
      <Field
        label={t('cupShape.firstRoundTeamCount')}
        required
        message={
          lockFirstRound ? t('cupShape.firstRoundLockedHint') : undefined
        }
      >
        <ChoiceTileGroup
          className="structure-add-phase__bracket-tiles structure-cup-shape__team-tiles"
          aria-label={t('cupShape.firstRoundTeamCount')}
        >
          {CUP_FIRST_ROUND_QUICK_TEAM_TILES.map((teams) => {
            const confrontations = teams / 2;
            return (
              <ChoiceTile
                key={teams}
                role="radio"
                layout="inline"
                reserveSelectionMark
                label={String(teams)}
                aria-label={t('cupShape.teamsTileWithConfrontations', {
                  teams,
                  count: confrontations,
                })}
                selected={teamCount === teams && !customActive}
                disabled={lockFirstRound || teams > maxTeams}
                description={
                  teams > maxTeams
                    ? t('cupShape.exceedsEntryCap', {
                        maxTeams: competitionMaximumTeams,
                      })
                    : t('cupShape.confrontationsFromTeamCount', {
                        count: confrontations,
                      })
                }
                onChange={(selected) => {
                  if (!selected || lockFirstRound) return;
                  setCustomActive(false);
                  setCustomTeamDraft(null);
                  pickTeamCount(teams, true);
                }}
              />
            );
          })}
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
                  min={MIN_FIRST_ROUND_TEAM_COUNT}
                  max={maxTeams}
                  step={2}
                  value={displayTeamCount}
                  disabled={lockFirstRound}
                  aria-labelledby={customRadioId}
                  aria-invalid={customTeamInvalid ? true : undefined}
                  controlsLayout="split"
                  onChange={(value) => {
                    if (value == null || lockFirstRound) return;
                    pickTeamCount(value, true);
                  }}
                  onBlur={(event) => {
                    const parsed = Number(event.target.value);
                    pickTeamCount(
                      Number.isFinite(parsed) ? parsed : teamCount,
                      true,
                    );
                  }}
                />
              </div>
            ) : null}
          </div>
        </ChoiceTileGroup>
      </Field>

      {customTeamInvalid ? (
        <Alert tone="danger" role="alert">
          <p>{t('cupShape.evenTeamCountRequired')}</p>
        </Alert>
      ) : null}

      <Field label={t('cupShape.roundCount')} required>
        <ChoiceTileGroup
          className="structure-add-phase__bracket-tiles structure-add-phase__bracket-tiles--cup-rounds"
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
        </ChoiceTileGroup>
      </Field>

      {thirdPlaceAvailable ? (
        <SwitchPanel
          title={t('cupShape.thirdPlace')}
          description={t('cupShape.thirdPlaceHint')}
          checked={state.thirdPlace}
          onChange={(checked) => {
            onChange({ ...state, thirdPlace: checked });
          }}
          switchLabel={t('cupShape.thirdPlace')}
        />
      ) : null}

      <div className="structure-cup-mini-preview-wrap">
        <CupMiniSchematicPreview
          firstRoundConfrontations={state.firstRoundConfrontations}
          roundCount={state.cupRoundCount}
          thirdPlace={state.thirdPlace}
        />
      </div>
    </>
  );
}
