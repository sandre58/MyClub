import { lazy, Suspense, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Dialog } from '../../../design-system/components/Dialog';
import { WaitMark } from '../../../design-system/components/WaitMark';
import type { StructureSwissDrawDialogProps } from './StructureSwissDrawDialog';

const StructureSwissDrawDialog = lazy(() =>
  import('./StructureSwissDrawDialog').then((module) => ({
    default: module.StructureSwissDrawDialog,
  })),
);

export function StructureSwissDrawDialogHost(
  props: StructureSwissDrawDialogProps,
) {
  const [keepMounted, setKeepMounted] = useState(props.open);
  if (props.open && !keepMounted) {
    setKeepMounted(true);
  }

  if (!props.open && !keepMounted) {
    return null;
  }

  return (
    <Suspense
      fallback={
        props.open ? (
          <SwissDrawDialogChunkFallback
            onClose={props.onClose}
          />
        ) : null
      }
    >
      <StructureSwissDrawDialog {...props} />
    </Suspense>
  );
}

function SwissDrawDialogChunkFallback({ onClose }: { onClose: () => void }) {
  const { t: tDraw } = useTranslation('draw');
  const { t: tCommon } = useTranslation('common');

  return (
    <Dialog
      open
      onClose={onClose}
      title={tDraw('swissDraw.title')}
      size="lg"
      closeLabel={tCommon('close')}
    >
      <div className="structure-draw-dialog structure-draw-dialog--chunk-loading ds-scroll-safe">
        <WaitMark size="region">{tDraw('swissDraw.loading')}</WaitMark>
      </div>
    </Dialog>
  );
}