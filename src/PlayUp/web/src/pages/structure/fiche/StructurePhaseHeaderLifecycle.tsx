import type { ReactNode } from 'react';

import type {
  CompetitionStatus,
  StructureStageHubSummary,
} from '../../../types';
import { shouldShowMatchsLifecycle } from '../../../model/structure/fiche/structurePhaseStatusBandModel';
import {
  StructurePhaseDraftMatchsPrepare,
  StructurePhaseMatchsLifecycleBlock,
} from '../matchs/StructurePhaseMatchsLifecycleBlock';

function HeaderLifecycleChrome({ children }: { children: ReactNode }) {
  return <div className="structure-fiche__header-lifecycle">{children}</div>;
}

export function StructurePhaseHeaderLifecycle({
  competitionId,
  stage,
  competitionStatus = null,
  productionBusy = false,
}: {
  competitionId: string;
  stage: StructureStageHubSummary;
  competitionStatus?: CompetitionStatus | null;
  productionBusy?: boolean;
}) {
  if (!shouldShowMatchsLifecycle(stage)) {
    return null;
  }

  if (stage.status === 'Draft') {
    return (
      <HeaderLifecycleChrome>
        <StructurePhaseDraftMatchsPrepare
          competitionId={competitionId}
          stage={stage}
          competitionStatus={competitionStatus}
          part="header"
        />
      </HeaderLifecycleChrome>
    );
  }

  if (stage.status === 'Completed') {
    return null;
  }

  return (
    <HeaderLifecycleChrome>
      <StructurePhaseMatchsLifecycleBlock
        competitionId={competitionId}
        stage={stage}
        productionBusy={productionBusy}
        part="header"
      />
    </HeaderLifecycleChrome>
  );
}
