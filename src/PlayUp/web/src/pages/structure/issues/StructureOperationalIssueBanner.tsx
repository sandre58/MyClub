import { useTranslation } from 'react-i18next';
import { structureDiagnosticTone } from './structureDiagnosticPresentation';
import {
  resolveStructureDiagnosticIssueDescriptionKey,
  resolveStructureDiagnosticIssueTitleKey,
} from './structurePausedDiagnosticCopy';
import type { StructureDiagnosticSeverityContext } from './structureDiagnosticSeverity';
import { StripOperationalDiagnosticMessage } from '../fiche/structureOperationalStripUi';
import { resolveCupExploitationIncompleteEntryDescription } from './cupExploitationIncompleteEntryPresentation';
import type { StructureStageHubSummary } from '../../../types';

export function StructureOperationalIssueBanner({
  codes,
  diagnosticContext,
  stage,
}: {
  codes: string[];
  diagnosticContext?: StructureDiagnosticSeverityContext;
  stage?: StructureStageHubSummary;
}) {
  const { t } = useTranslation('structure');

  if (codes.length === 0) {
    return null;
  }

  const stageStatus = diagnosticContext?.stageStatus ?? null;

  return (
    <div className="structure-operational-strip__message-stack">
      {codes.map((code) => {
        const tone = structureDiagnosticTone(code, diagnosticContext);
        const copyContext = {
          compositionEntryCount: diagnosticContext?.compositionEntryCount,
          compositionCapacity: diagnosticContext?.compositionCapacity,
        };
        const titleKey = resolveStructureDiagnosticIssueTitleKey(
          code,
          stageStatus,
          copyContext,
        );
        const descriptionKey = resolveStructureDiagnosticIssueDescriptionKey(
          code,
          stageStatus,
          copyContext,
        );
        const cupExploitationDescription =
          code === 'CupExploitationIncompleteEntry' && stage
            ? resolveCupExploitationIncompleteEntryDescription(stage, t)
            : null;
        return (
          <StripOperationalDiagnosticMessage key={code} tone={tone}>
            <span className="structure-operational-strip__diagnostic-copy">
              <span>{t(titleKey, { defaultValue: code })}</span>
              {cupExploitationDescription ? (
                <span className="structure-operational-strip__diagnostic-description">
                  {cupExploitationDescription}
                </span>
              ) : descriptionKey ? (
                <span className="structure-operational-strip__diagnostic-description">
                  {t(descriptionKey)}
                </span>
              ) : null}
            </span>
          </StripOperationalDiagnosticMessage>
        );
      })}
    </div>
  );
}
