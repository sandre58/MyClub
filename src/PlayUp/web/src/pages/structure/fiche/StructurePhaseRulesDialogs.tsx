import type { Dispatch, SetStateAction } from 'react';
import type { StructureStageHubSummary, StructureView } from '../../../types';
import {
  QualificationRulesDialog,
  ProgressionRulesDialog,
} from '../schematic/StructureGraphDialogs';
import { StructureFinalRankingDialog } from '../intents/StructureFinalRankingDialog';
import {
  DrawRulesDialog,
  MatchRulesDialog,
  StandingRulesDialog,
  TieFormatDialog,
} from '../regulation/StructureRegulationDialogs';
import type { EditTarget } from './useStructurePhaseDeepLink';

/** Exit, final ranking and draw rules editors. */
export function StructurePhaseRulesDialogs({
  data,
  stage,
  rulesSourceStageId,
  edit,
  setEdit,
  closeRulesEdit,
  canAuthorDrawRulesP1,
  drawRulesLocked,
}: {
  data: StructureView;
  stage: StructureStageHubSummary;
  rulesSourceStageId: string | null;
  edit: EditTarget;
  setEdit: Dispatch<SetStateAction<EditTarget>>;
  closeRulesEdit: () => void;
  canAuthorDrawRulesP1: boolean;
  drawRulesLocked: boolean;
}) {
  // A source stage removed meanwhile closes its editor.
  const rulesStage =
    rulesSourceStageId == null
      ? stage
      : data.stages.find((row) => row.stageId === rulesSourceStageId);
  const openedFromDestinationStageId =
    rulesStage != null && rulesStage.stageId !== stage.stageId
      ? stage.stageId
      : null;

  return (
    <>
      {rulesStage ? (
        <QualificationRulesDialog
          data={data}
          stage={rulesStage}
          open={edit === 'qualification'}
          onClose={closeRulesEdit}
          openedFromDestinationStageId={openedFromDestinationStageId}
        />
      ) : null}
      {rulesStage ? (
        <ProgressionRulesDialog
          data={data}
          stage={rulesStage}
          open={edit === 'progression'}
          onClose={closeRulesEdit}
          openedFromDestinationStageId={openedFromDestinationStageId}
        />
      ) : null}
      <StructureFinalRankingDialog
        key={stage.stageId}
        data={data}
        stage={stage}
        open={edit === 'placement'}
        onClose={() => setEdit(null)}
      />
      <DrawRulesDialog
        competitionId={data.competitionId}
        stage={stage}
        structureStages={data.stages}
        open={
          canAuthorDrawRulesP1 &&
          (edit === 'tirage-activate' || edit === 'tirage-params')
        }
        onClose={() => setEdit(null)}
        intent={edit === 'tirage-activate' ? 'activate' : 'params'}
        rulesLocked={edit === 'tirage-params' && drawRulesLocked}
      />
    </>
  );
}

/** Confrontation, match and standing rules editors. */
export function StructurePhaseRegulationDialogs({
  data,
  stage,
  edit,
  setEdit,
}: {
  data: StructureView;
  stage: StructureStageHubSummary;
  edit: EditTarget;
  setEdit: Dispatch<SetStateAction<EditTarget>>;
}) {
  return (
    <>
      <TieFormatDialog
        competitionId={data.competitionId}
        stage={stage}
        structureStages={data.stages}
        open={edit === 'confrontation'}
        onClose={() => setEdit(null)}
      />
      <MatchRulesDialog
        data={data}
        stage={stage}
        open={edit === 'matchs' || edit === 'rebind-match'}
        onClose={() => setEdit(null)}
      />
      <StandingRulesDialog
        data={data}
        stage={stage}
        open={edit === 'classement' || edit === 'rebind-standing'}
        onClose={() => setEdit(null)}
      />
    </>
  );
}
