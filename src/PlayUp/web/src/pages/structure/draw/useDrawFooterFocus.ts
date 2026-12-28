import type { RefObject } from 'react';
import { useLayoutEffect } from 'react';
import { pickDrawFooterFocusAfterRelease } from '../../../model/structure/draw/drawUi';
import type { ConfirmKind } from './StructureDrawConfirmDialogs';

export function useDrawFooterFocus({
  open,
  confirm,
  busy,
  footerSignature,
  isFetching,
  focusedFooterRef,
  pendingReleaseFocusRef,
}: {
  open: boolean;
  confirm: ConfirmKind | null;
  busy: boolean;
  footerSignature: string;
  isFetching: boolean;
  focusedFooterRef: RefObject<HTMLButtonElement | null>;
  pendingReleaseFocusRef: RefObject<boolean>;
}) {
  useLayoutEffect(() => {
    if (!open || !pendingReleaseFocusRef.current) {
      return;
    }
    if (confirm != null || busy || isFetching) {
      return;
    }
    const timer = window.setTimeout(() => {
      pendingReleaseFocusRef.current = false;
      const dialog = document
        .querySelector('.structure-draw-dialog')
        ?.closest('[role="dialog"]');
      if (!dialog) {
        return;
      }
      const target = pickDrawFooterFocusAfterRelease(dialog);
      target?.focus({ preventScroll: true });
      const now = document.activeElement;
      if (
        now instanceof HTMLButtonElement &&
        !now.disabled &&
        now.closest('.structure-draw-footer')
      ) {
        focusedFooterRef.current = now;
      }
    }, 160);
    return () => window.clearTimeout(timer);
  }, [
    open,
    confirm,
    busy,
    footerSignature,
    isFetching,
    focusedFooterRef,
    pendingReleaseFocusRef,
  ]);

  useLayoutEffect(() => {
    if (!open) {
      focusedFooterRef.current = null;
      return;
    }
    if (confirm != null || busy || pendingReleaseFocusRef.current) {
      return;
    }
    const previous = focusedFooterRef.current;
    const buttonLost =
      previous != null && (!previous.isConnected || previous.disabled);
    const dialog = document
      .querySelector('.structure-draw-dialog')
      ?.closest('[role="dialog"]');
    const active = document.activeElement;
    const outsideDialog =
      !(active instanceof Node) ||
      active === document.body ||
      active === document.documentElement ||
      (dialog != null && !dialog.contains(active));
    const landedElsewhere =
      active instanceof HTMLElement &&
      active !== previous &&
      active.isConnected &&
      dialog?.contains(active) === true;
    if (dialog && ((buttonLost && !landedElsewhere) || outsideDialog)) {
      pickDrawFooterFocusAfterRelease(dialog)?.focus({
        preventScroll: true,
      });
    }
    const now = document.activeElement;
    if (
      now instanceof HTMLButtonElement &&
      !now.disabled &&
      now.closest('.structure-draw-footer')
    ) {
      focusedFooterRef.current = now;
    }
  }, [
    open,
    confirm,
    footerSignature,
    busy,
    focusedFooterRef,
    pendingReleaseFocusRef,
  ]);
}
