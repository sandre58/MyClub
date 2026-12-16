import {
  Check,
  CheckCircle2,
  ChevronDown,
  ChevronLeft,
  ChevronRight,
  ChevronUp,
  CircleAlert,
  Copy,
  GripVertical,
  Info,
  Minus,
  Pin,
  Pipette,
  Plus,
  Trash2,
  TriangleAlert,
  X,
} from 'lucide-react';
import type { SVGProps } from 'react';
import { LucideIcon, type IconSize } from './Icon';

/**
 * Generic interface icons used by design-system components.
 * Names say what the glyph does, never which product screen uses it:
 * application icon sets (domain, navigation) live in each app and may
 * re-export these.
 */

type CoreIconProps = SVGProps<SVGSVGElement> & { size?: IconSize };

/** Confirm / selected. */
export function CheckIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={Check} size={size} {...props} />;
}

/** Done / success state. */
export function CheckCircleIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={CheckCircle2} size={size} {...props} />;
}

/** Close / dismiss / clear. */
export function CloseIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={X} size={size} {...props} />;
}

export function ChevronDownIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={ChevronDown} size={size} {...props} />;
}

export function ChevronUpIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={ChevronUp} size={size} {...props} />;
}

/** Back / previous step. */
export function ChevronLeftIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={ChevronLeft} size={size} {...props} />;
}

/** Forward / drill-down. */
export function ChevronRightIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={ChevronRight} size={size} {...props} />;
}

export function CopyIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={Copy} size={size} {...props} />;
}

/** Drag handle. */
export function GripIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={GripVertical} size={size} {...props} />;
}

export function InfoIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={Info} size={size} {...props} />;
}

export function MinusIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={Minus} size={size} {...props} />;
}

export function PlusIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={Plus} size={size} {...props} />;
}

/** Pinned / fixed in place. */
export function PinIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={Pin} size={size} {...props} />;
}

/** Eyedropper (color picker). */
export function PipetteIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={Pipette} size={size} {...props} />;
}

/** Delete. */
export function TrashIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={Trash2} size={size} {...props} />;
}

/** Attention: something to handle (not an error). */
export function AttentionIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={TriangleAlert} size={size} {...props} />;
}

/** Error / blocking issue. */
export function AlertCircleIcon({ size, ...props }: CoreIconProps) {
  return <LucideIcon icon={CircleAlert} size={size} {...props} />;
}
