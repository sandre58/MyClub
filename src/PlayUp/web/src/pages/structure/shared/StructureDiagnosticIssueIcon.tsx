import {
  IncompleteStageIssueIcon,
  OverviewAttentionIcon,
  StructureIssueIcon,
} from '../../../playup-ui/icons/contentIcons';
import type { IconSize } from '@myclub/design-system';
import type { StructureDiagnosticTone } from '../../../model/structure/issues/structureDiagnosticPresentation';

export function StructureDiagnosticIssueIcon({
  tone,
  size = 'sm',
}: {
  tone: StructureDiagnosticTone;
  size?: IconSize;
}) {
  switch (tone) {
    case 'progress':
      return <IncompleteStageIssueIcon size={size} aria-hidden="true" />;
    case 'attention':
      return <OverviewAttentionIcon size={size} aria-hidden="true" />;
    default:
      return <StructureIssueIcon size={size} aria-hidden="true" />;
  }
}
