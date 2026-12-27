import type { CSSProperties } from 'react';

export type OverlayVerticalAxis = 'below' | 'above';
export type TooltipVerticalAxis = 'top' | 'bottom';

export function rootFontSizePx(): number {
  if (typeof document === 'undefined') {
    return 16;
  }
  const parsed = Number.parseFloat(
    getComputedStyle(document.documentElement).fontSize,
  );
  return Number.isFinite(parsed) && parsed > 0 ? parsed : 16;
}

export function remToPx(rem: number): number {
  return rem * rootFontSizePx();
}

export function clampPanelLeft(
  left: number,
  panelWidth: number,
  viewportPadPx: number,
): number {
  const viewportWidth =
    typeof window === 'undefined' ? panelWidth : window.innerWidth;
  let next = left;
  if (next + panelWidth > viewportWidth - viewportPadPx) {
    next = Math.max(viewportPadPx, viewportWidth - viewportPadPx - panelWidth);
  }
  return Math.max(viewportPadPx, next);
}

/** Popover flip: threshold or more space below than above the anchor top. */
export function preferBelowForPopover(
  spaceBelow: number,
  anchorTop: number,
  flipThresholdPx: number,
): boolean {
  return spaceBelow >= flipThresholdPx || spaceBelow >= anchorTop;
}

/** Select flip: threshold or more space below than above the anchor. */
export function preferBelowForSelect(
  spaceBelow: number,
  spaceAbove: number,
  flipThresholdPx: number,
): boolean {
  return spaceBelow >= flipThresholdPx || spaceBelow >= spaceAbove;
}

export function resolveTooltipSide(
  preferred: TooltipVerticalAxis,
  spaceAbove: number,
  spaceBelow: number,
  panelHeight: number,
): TooltipVerticalAxis {
  if (
    preferred === 'top' &&
    spaceAbove < panelHeight &&
    spaceBelow > spaceAbove
  ) {
    return 'bottom';
  }
  if (
    preferred === 'bottom' &&
    spaceBelow < panelHeight &&
    spaceAbove > spaceBelow
  ) {
    return 'top';
  }
  return preferred;
}

export function verticalFixedStyleBelowAbove(
  rect: DOMRect,
  side: OverlayVerticalAxis,
  gapPx: number,
): Pick<CSSProperties, 'top' | 'bottom'> {
  const preferBelow = side === 'below';
  return {
    top: preferBelow ? rect.bottom + gapPx : undefined,
    bottom: preferBelow
      ? undefined
      : typeof window === 'undefined'
        ? undefined
        : window.innerHeight - rect.top + gapPx,
  };
}

export function verticalFixedStyleTopBottom(
  rect: DOMRect,
  side: TooltipVerticalAxis,
  gapPx: number,
): Pick<CSSProperties, 'top' | 'bottom'> {
  return {
    top: side === 'bottom' ? rect.bottom + gapPx : undefined,
    bottom:
      side === 'top' && typeof window !== 'undefined'
        ? window.innerHeight - rect.top + gapPx
        : undefined,
  };
}

export function computeCaretInsetPx(
  anchorCenterX: number,
  left: number,
  panelWidth: number,
  caretSizePx: number,
  caretEdgePadPx: number,
): number {
  return Math.min(
    panelWidth - caretEdgePadPx - caretSizePx,
    Math.max(caretEdgePadPx, anchorCenterX - left - caretSizePx / 2),
  );
}

export type AnchoredPlacementListenerOptions = {
  /** Re-run placement on the next animation frame (measured size). */
  extraAnimationFrame?: boolean;
  /** Re-run when this element resizes (e.g. content-width popover). */
  observeResize?: HTMLElement | null;
};

/**
 * Shared resize / scroll / (optional) ResizeObserver wiring for anchored overlays.
 */
export function subscribeAnchoredPlacement(
  schedule: () => void,
  options?: AnchoredPlacementListenerOptions,
): () => void {
  schedule();
  if (options?.extraAnimationFrame) {
    window.requestAnimationFrame(schedule);
  }

  let observer: ResizeObserver | undefined;
  const observed = options?.observeResize;
  if (observed) {
    observer = new ResizeObserver(schedule);
    observer.observe(observed);
  }

  window.addEventListener('resize', schedule);
  window.addEventListener('scroll', schedule, true);
  return () => {
    window.removeEventListener('resize', schedule);
    window.removeEventListener('scroll', schedule, true);
    observer?.disconnect();
  };
}
