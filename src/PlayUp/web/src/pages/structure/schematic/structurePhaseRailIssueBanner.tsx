import { useTranslation } from 'react-i18next';

import type { StructureStageHubSummary, StructureView } from '../../../types';
import { StructureDiagnosticIssueIcon } from '../issues/StructureDiagnosticIssueIcon';
import { structureDiagnosticContextFromStage } from '../../../model/structure/issues/structureDiagnosticContext';
import { structureDiagnosticTone } from '../../../model/structure/issues/structureDiagnosticPresentation';
import {
  resolveStructureDiagnosticIssueDescriptionKey,
  resolveStructureDiagnosticIssueTitleKey,
} from '../../../model/structure/issues/structurePausedDiagnosticCopy';
import { structureDiagnosticIssueCopyFromStage } from '../../../model/structure/issues/structurePopulationShortfallPresentation';
import { CupExploitationIncompleteEntryBannerAction } from '../issues/CupExploitationIncompleteEntryBannerAction';
import { resolveCupExploitationIncompleteEntryDescription } from '../../../model/structure/issues/cupExploitationIncompleteEntryPresentation';

export function StructurePhaseRailIssueBanner({
  codes,
  data,
  stage,
  onCancelStart,
  cancelStartPending = false,
  cancelStartError = null,
}: {
  codes: readonly string[];
  data: StructureView;
  stage: StructureStageHubSummary;
  onCancelStart?: () => void;
  cancelStartPending?: boolean;
  cancelStartError?: unknown;
}) {
  const { t } = useTranslation('structure');

  if (codes.length === 0) {
    return null;
  }

  const diagnosticContext = structureDiagnosticContextFromStage(data, stage);
  const issueCopyContext = structureDiagnosticIssueCopyFromStage(stage);

  return (
    <ul className="structure-phase-rail__issues" role="list">
      {codes.map((code) => {
        const tone = structureDiagnosticTone(code, diagnosticContext);
        const titleKey = resolveStructureDiagnosticIssueTitleKey(
          code,
          diagnosticContext.stageStatus,
          issueCopyContext,
        );
        const descriptionKey = resolveStructureDiagnosticIssueDescriptionKey(
          code,
          diagnosticContext.stageStatus,
          issueCopyContext,
        );
        const cupExploitationDescription =
          code === 'CupExploitationIncompleteEntry'
            ? resolveCupExploitationIncompleteEntryDescription(stage, t)
            : null;
        return (
          <li
            key={code}
            className="structure-phase-rail__issue"
            data-tone={tone}
            role="status"
          >
            <span
              className="structure-phase-rail__issue-icon"
              aria-hidden="true"
            >
              <StructureDiagnosticIssueIcon tone={tone} />
            </span>
            <span className="structure-phase-rail__issue-copy">
              <span className="structure-phase-rail__issue-title">
                {t(titleKey, {
                  defaultValue: code,
                })}
              </span>
              {cupExploitationDescription ? (
                <span className="structure-phase-rail__issue-description">
                  {cupExploitationDescription}
                </span>
              ) : descriptionKey ? (
                <span className="structure-phase-rail__issue-description">
                  {t(descriptionKey)}
                </span>
              ) : null}
              {code === 'CupExploitationIncompleteEntry' && onCancelStart ? (
                <CupExploitationIncompleteEntryBannerAction
                  stage={stage}
                  onCancelStart={onCancelStart}
                  cancelStartPending={cancelStartPending}
                  cancelStartError={cancelStartError}
                />
              ) : null}
            </span>
          </li>
        );
      })}
    </ul>
  );
}
