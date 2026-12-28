import type { ReactNode } from 'react';
import { Button } from '@myclub/design-system';
import { ConfirmDialog } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { CheckIcon } from '../../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../../playup-ui/icons/shellIcons';
import { PendingLabel } from '../../../ui';

type DiscardCopy = {
  title: string;
  message: string;
  confirmLabel: string;
  cancelLabel: string;
  closeLabel: string;
};

type StructureIntentEditorShellProps = {
  open: boolean;
  onRequestClose: () => void;
  title: string;
  description?: string;
  closeLabel: string;
  closeDisabled: boolean;
  discardOpen: boolean;
  onDiscardCancel: () => void;
  onDiscardConfirm: () => void;
  discardCopy: DiscardCopy;
  footerStatus?: ReactNode;
  cancelLabel: string;
  saveLabel: string;
  savingLabel: string;
  savePending: boolean;
  saveDisabled: boolean;
  saveDirty: boolean;
  onSave: () => void;
  figuresBanner: ReactNode;
  bannerAlert?: ReactNode;
  children: ReactNode;
  /** e.g. `structure-attribution` for final ranking layout overrides. */
  contentClassName?: string;
};

export function StructureIntentEditorShell({
  open,
  onRequestClose,
  title,
  description,
  closeLabel,
  closeDisabled,
  discardOpen,
  onDiscardCancel,
  onDiscardConfirm,
  discardCopy,
  footerStatus,
  cancelLabel,
  saveLabel,
  savingLabel,
  savePending,
  saveDisabled,
  saveDirty,
  onSave,
  figuresBanner,
  bannerAlert,
  children,
  contentClassName,
}: StructureIntentEditorShellProps) {
  const rootClass = ['structure-intent-editor', contentClassName]
    .filter(Boolean)
    .join(' ');

  return (
    <>
      <Dialog
        open={open}
        onClose={onRequestClose}
        title={title}
        description={description}
        size="lg"
        height="fixed"
        closeLabel={closeLabel}
        closeDisabled={closeDisabled}
        trapFocus={!discardOpen}
        footerStatus={footerStatus}
        footer={
          <>
            <Button
              variant="secondary"
              disabled={savePending || discardOpen}
              onClick={onRequestClose}
              icon={<CloseIcon size="sm" />}
            >
              {cancelLabel}
            </Button>
            <Button
              variant="primary"
              disabled={saveDisabled || !saveDirty}
              onClick={onSave}
              icon={savePending ? undefined : <CheckIcon size="sm" />}
            >
              {savePending ? (
                <PendingLabel>{savingLabel}</PendingLabel>
              ) : (
                saveLabel
              )}
            </Button>
          </>
        }
      >
        <div className={rootClass}>
          {figuresBanner}
          {bannerAlert}
          {children}
        </div>
      </Dialog>

      <ConfirmDialog
        open={discardOpen}
        title={discardCopy.title}
        message={discardCopy.message}
        confirmLabel={discardCopy.confirmLabel}
        cancelLabel={discardCopy.cancelLabel}
        closeLabel={discardCopy.closeLabel}
        danger
        onCancel={onDiscardCancel}
        onConfirm={onDiscardConfirm}
      />
    </>
  );
}
