import { useTranslation } from 'react-i18next';
import {
  OverviewAttentionIcon,
  StructureIssueIcon,
} from '../../../playup-ui/icons/contentIcons';
import { structureReadinessHintTitle } from '../../../model/structure/issues/structureAnomalyHintCopy';
import { StructurePageHeadReadinessStatus } from '../shared/structurePageHeadReadinessStatus';

/** PageHead readiness signal — existence only (no catalogue, no CTAs). */
export function StructureReadinessHint({
  severity,
}: {
  severity: 'error' | 'warning';
}) {
  const { t } = useTranslation('structure');
  const title = structureReadinessHintTitle({ t, severity });
  const isError = severity === 'error';

  return (
    <StructurePageHeadReadinessStatus
      tone={isError ? 'error' : 'attention'}
      icon={
        isError ? (
          <StructureIssueIcon size="sm" />
        ) : (
          <OverviewAttentionIcon size="sm" />
        )
      }
    >
      {title}
    </StructurePageHeadReadinessStatus>
  );
}

/** @deprecated Use StructureReadinessHint severity="error" */
export function StructureAnomalyHint() {
  return <StructureReadinessHint severity="error" />;
}
