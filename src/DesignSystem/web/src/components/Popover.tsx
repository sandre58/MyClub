import {
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  type CSSProperties,
  type ReactNode,
  type RefObject,
} from 'react';
import { createPortal } from 'react-dom';
import { useDismissLayer } from '../hooks/useDismissLayer';
import { usePresence } from '../hooks/usePresence';
import { useResetWhenHidden } from '../hooks/useResetWhenHidden';
import { DS_MOTION_EXIT_MS } from '../motion';
import { DS_Z_INDEX_POPOVER } from '../overlayZIndex';
import {
  clampPanelLeft,
  computeCaretInsetPx,
  preferBelowForPopover,
  remToPx,
  subscribeAnchoredPlacement,
  verticalFixedStyleBelowAbove,
} from '../overlayPlacement';

export type PopoverAlign = 'start' | 'end';
export type PopoverSide = 'below' | 'above';

const GAP_PX = 8;
const VIEWPORT_PAD_PX = 16;
const CARET_SIZE_PX = 8;
/** Keep caret inset away from rounded corners. */
const CARET_EDGE_PAD_PX = 12;

export type PopoverProps = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** Element used for placement and “inside” hit-testing with the panel. */
  anchorRef: RefObject<HTMLElement | null>;
  children: ReactNode;
  id?: string;
  className?: string;
  'aria-label'?: string;
  role?: 'dialog' | 'menu' | 'listbox';
  /** Horizontal alignment to the anchor. Default `start`. */
  align?: PopoverAlign;
  /** Preferred panel width in CSS pixels. */
  width?: number;
  /**
   * Size the panel from content width (honours CSS min/max on the panel),
   * instead of stretching to the anchor or a fixed width.
   */
  contentWidth?: boolean;
  /**
   * Prefer placing below the anchor when at least this many pixels remain
   * below (otherwise flip above). Default 280.
   */
  flipThreshold?: number;
  zIndex?: number;
  /**
   * When false, Escape / outside click do not close.
   * Called as a function when a dismiss is attempted (e.g. eyedropper).
   */
  dismissEnabled?: boolean | (() => boolean);
};

function isDismissEnabled(
  dismissEnabled: boolean | (() => boolean) | undefined,
): boolean {
  if (dismissEnabled === undefined) {
    return true;
  }
  return typeof dismissEnabled === 'function'
    ? dismissEnabled()
    : dismissEnabled;
}

type Placement = {
  style: CSSProperties;
  side: PopoverSide;
};

/**
 * Anchored surface panel — portal + fixed placement + Escape / outside dismiss.
 * Presentation chrome via `.ds-popover` (including caret notch + enter/exit).
 */
export function Popover({
  open,
  onOpenChange,
  anchorRef,
  children,
  id,
  className,
  'aria-label': ariaLabel,
  role = 'dialog',
  align = 'start',
  width,
  contentWidth = false,
  flipThreshold = 280,
  zIndex = DS_Z_INDEX_POPOVER,
  dismissEnabled = true,
}: PopoverProps) {
  const panelRef = useRef<HTMLDivElement>(null);
  const [placement, setPlacement] = useState<Placement | undefined>();
  const { present, state } = usePresence(open, DS_MOTION_EXIT_MS);

  useResetWhenHidden(present, () => {
    setPlacement(undefined);
  });

  useLayoutEffect(() => {
    if (!present) {
      return;
    }

    function placePanel() {
      const anchor = anchorRef.current;
      if (!anchor) {
        return;
      }

      const rect = anchor.getBoundingClientRect();
      const viewportMax = window.innerWidth - VIEWPORT_PAD_PX * 2;
      const panelEl = panelRef.current;
      let panelWidth: number;
      const minContent = remToPx(12);
      const maxContent = remToPx(22);
      if (contentWidth) {
        const measuredRect = panelEl?.getBoundingClientRect().width ?? 0;
        const measuredScroll = panelEl?.scrollWidth ?? 0;
        const measured =
          measuredRect > 0
            ? measuredRect
            : measuredScroll > 0
              ? measuredScroll
              : minContent;
        panelWidth = Math.min(
          viewportMax,
          Math.max(minContent, Math.min(maxContent, measured)),
        );
      } else {
        panelWidth = Math.min(
          viewportMax,
          width ?? Math.max(rect.width, remToPx(16)),
        );
      }

      let left = align === 'end' ? rect.right - panelWidth : rect.left;
      left = clampPanelLeft(left, panelWidth, VIEWPORT_PAD_PX);

      const spaceBelow = window.innerHeight - rect.bottom - GAP_PX;
      const preferBelow = preferBelowForPopover(
        spaceBelow,
        rect.top,
        flipThreshold,
      );
      const side: PopoverSide = preferBelow ? 'below' : 'above';

      const anchorCenterX = rect.left + rect.width / 2;
      const caretInset = computeCaretInsetPx(
        anchorCenterX,
        left,
        panelWidth,
        CARET_SIZE_PX,
        CARET_EDGE_PAD_PX,
      );

      setPlacement({
        side,
        style: {
          position: 'fixed',
          ...verticalFixedStyleBelowAbove(rect, side, GAP_PX),
          left,
          width: panelWidth,
          zIndex,
          ['--ds-popover-caret-inset' as string]: `${caretInset}px`,
        },
      });
    }

    return subscribeAnchoredPlacement(placePanel, {
      extraAnimationFrame: contentWidth,
      observeResize: contentWidth ? panelRef.current : null,
    });
  }, [present, align, width, contentWidth, flipThreshold, zIndex, anchorRef]);

  useDismissLayer(open, () => {
    if (!isDismissEnabled(dismissEnabled)) {
      return;
    }
    onOpenChange(false);
  });

  useEffect(() => {
    if (!open) {
      return;
    }

    function onPointerDown(event: MouseEvent) {
      if (!isDismissEnabled(dismissEnabled)) {
        return;
      }
      const target = event.target as Node;
      if (
        anchorRef.current?.contains(target) ||
        panelRef.current?.contains(target)
      ) {
        return;
      }
      onOpenChange(false);
    }

    document.addEventListener('mousedown', onPointerDown);
    return () => {
      document.removeEventListener('mousedown', onPointerDown);
    };
  }, [open, onOpenChange, dismissEnabled, anchorRef]);

  if (!present || !placement || typeof document === 'undefined') {
    return null;
  }

  return createPortal(
    <div
      ref={panelRef}
      id={id}
      className={['ds-popover', className].filter(Boolean).join(' ')}
      role={role}
      aria-label={ariaLabel}
      aria-hidden={open ? undefined : true}
      style={placement.style}
      data-align={align}
      data-side={placement.side}
      data-state={state}
    >
      {children}
    </div>,
    document.body,
  );
}
