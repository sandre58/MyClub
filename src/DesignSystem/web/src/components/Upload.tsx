import {
  useRef,
  type ChangeEvent,
  type KeyboardEvent,
  type ReactNode,
} from 'react';
import { PlusIcon, TrashIcon } from '../icons/coreIcons';
import { useDesignSystemLabels } from '../labels';
import { Tooltip } from './Tooltip';

export type UploadProps = {
  /** Object URL / remote URL; null = empty unless `fallback` is given. */
  value: string | null;
  /**
   * Filled preview shown when there is no image (e.g. an app's letter mark).
   * Omit to show the empty « import » state.
   */
  fallback?: ReactNode;
  uploading?: boolean;
  disabled?: boolean;
  accept?: string;
  emptyLabel?: string;
  removeLabel?: string;
  onChange: (nextUrl: string | null, file: File | null) => void;
};

/**
 * Single picture-card upload — image (or app-provided fallback) in card,
 * hover remove, loading overlay.
 */
export function Upload({
  value,
  fallback,
  uploading = false,
  disabled = false,
  accept = 'image/png,image/jpeg,image/webp',
  emptyLabel,
  removeLabel,
  onChange,
}: UploadProps) {
  const dsLabels = useDesignSystemLabels();
  const resolvedEmptyLabel = emptyLabel ?? dsLabels.uploadImport;
  const resolvedRemoveLabel = removeLabel ?? dsLabels.remove;

  function sanitizeImageSrc(input: string | null): string | null {
    if (!input) {
      return null;
    }
    if (input.startsWith('blob:')) {
      return input;
    }
    if (input.startsWith('data:image/')) {
      return input;
    }
    try {
      const parsed = new URL(input, window.location.origin);
      if (parsed.protocol === 'http:' || parsed.protocol === 'https:') {
        return parsed.toString();
      }
    } catch {
      return null;
    }
    return null;
  }

  const inputRef = useRef<HTMLInputElement>(null);
  const safeValue = sanitizeImageSrc(value);
  const filled = Boolean(safeValue) || fallback != null;
  const busy = disabled || uploading;

  function onFileChange(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0] ?? null;
    event.target.value = '';
    if (!file) {
      return;
    }
    const url = URL.createObjectURL(file);
    onChange(url, file);
  }

  function clear(event: {
    stopPropagation: () => void;
    preventDefault: () => void;
  }) {
    event.stopPropagation();
    event.preventDefault();
    if (busy) {
      return;
    }
    onChange(null, null);
  }

  function onCardKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      if (!busy) {
        inputRef.current?.click();
      }
    }
  }

  return (
    <div
      className="ds-upload"
      data-filled={filled ? 'true' : 'false'}
      data-uploading={uploading ? 'true' : 'false'}
      data-disabled={disabled ? 'true' : 'false'}
      role="button"
      tabIndex={busy ? -1 : 0}
      aria-label={resolvedEmptyLabel}
      aria-busy={uploading || undefined}
      onKeyDown={onCardKeyDown}
      onClick={() => {
        if (!busy) {
          inputRef.current?.click();
        }
      }}
    >
      <input
        ref={inputRef}
        className="ds-upload__file"
        type="file"
        accept={accept}
        disabled={busy}
        tabIndex={-1}
        aria-hidden="true"
        hidden={uploading}
        onChange={onFileChange}
        onClick={(event) => event.stopPropagation()}
      />

      {safeValue ? (
        <span className="ds-upload__preview">
          <img className="ds-upload__img" src={safeValue} alt="" />
        </span>
      ) : fallback != null ? (
        <span className="ds-upload__preview">{fallback}</span>
      ) : uploading ? null : (
        <span className="ds-upload__empty">
          <PlusIcon size="md" aria-hidden="true" />
          <span className="ds-upload__empty-label">{resolvedEmptyLabel}</span>
        </span>
      )}

      {filled && !uploading ? (
        <div className="ds-upload__toolbar">
          <Tooltip content={resolvedRemoveLabel}>
            <button
              type="button"
              className="ds-upload__toolbar-btn"
              aria-label={resolvedRemoveLabel}
              disabled={busy}
              onClick={clear}
            >
              <TrashIcon size="sm" aria-hidden="true" />
            </button>
          </Tooltip>
        </div>
      ) : null}

      {uploading ? (
        <span className="ds-upload__loading" aria-hidden="true">
          <span className="ds-spinner" />
        </span>
      ) : null}
    </div>
  );
}
