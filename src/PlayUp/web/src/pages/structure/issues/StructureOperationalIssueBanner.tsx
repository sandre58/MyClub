import { useTranslation } from 'react-i18next';
import { structureDiagnosticTone } from '../../../model/structure/issues/structureDiagnosticPresentation';
import {
  resolveStructureDiagnosticIssueDescriptionKey,
  resolveStructureDiagnosticIssueTitleKey,
} from '../../../model/structure/issues/structurePausedDiagnosticCopy';
import type { StructureDiagnosticSeverityContext } from '../../../model/structure/issues/structureDiagnosticSeverity';
import { StripOperationalDiagnosticMessage } from '../shared/structureOperationalStripUi';

export function StructureOperationalIssueBanner({
  codes,
  diagnosticContext,
}: {
  codes: string[];
  diagnosticContext?: StructureDiagnosticSeverityContext;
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
        return (
          <StripOperationalDiagnosticMessage key={code} tone={tone}>
            <span className="structure-operational-strip__diagnostic-copy">
              <span>{t(titleKey, { defaultValue: code })}</span>
              {descriptionKey ? (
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
