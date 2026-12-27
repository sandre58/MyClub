import {
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
  type CSSProperties,
  type KeyboardEvent,
  type ReactNode,
} from 'react';
import { createPortal } from 'react-dom';
import { CloseIcon, ChevronDownIcon } from '../icons/coreIcons';
import { useDismissLayer } from '../hooks/useDismissLayer';
import { useDesignSystemLabels } from '../labels';
import { usePresence } from '../hooks/usePresence';
import { Tooltip } from './Tooltip';

export type SelectOption = {
  value: string;
  label: string;
  disabled?: boolean;
  /** Optional leading mark (e.g. locale flag) — shown in list and on closed trigger when `leadingIcon` is omitted. */
  leading?: ReactNode;
};

export type SelectProps = {
  options: SelectOption[];
  value?: string | null;
  defaultValue?: string | null;
  onChange?: (value: string | null) => void;
  placeholder?: string;
  disabled?: boolean;
  invalid?: boolean;
  leadingIcon?: ReactNode;
  allowClear?: boolean;
  clearLabel?: string;
  id?: string;
  'aria-label'?: string;
  'aria-labelledby'?: string;
  'aria-describedby'?: string;
  className?: string;
};

function isEnabled(option: SelectOption) {
  return !option.disabled;
}

function firstEnabledIndex(options: SelectOption[]) {
  return options.findIndex(isEnabled);
}

function lastEnabledIndex(options: SelectOption[]) {
  for (let index = options.length - 1; index >= 0; index -= 1) {
    if (isEnabled(options[index])) {
      return index;
    }
  }
  return -1;
}

function nextEnabledIndex(
  options: SelectOption[],
  from: number,
  direction: 1 | -1,
) {
  if (options.length === 0) {
    return -1;
  }

  let index = from;
  for (let step = 0; step < options.length; step += 1) {
    index += direction;
    if (index < 0 || index >= options.length) {
      return from;
    }
    if (isEnabled(options[index])) {
      return index;
    }
  }
  return from;
}

function initialActiveIndex(options: SelectOption[], current: string | null) {
  if (current != null) {
    const selected = options.findIndex(
      (option) => option.value === current && isEnabled(option),
    );
    if (selected >= 0) {
      return selected;
    }
  }
  return firstEnabledIndex(options);
}

function isPrintableTypeAheadKey(event: KeyboardEvent) {
  return (
    event.key.length === 1 &&
    !event.ctrlKey &&
    !event.metaKey &&
    !event.altKey &&
    !event.defaultPrevented
  );
}

function indexForTypeAhead(
  options: SelectOption[],
  prefix: string,
  activeIndex: number,
) {
  const lower = prefix.toLowerCase();
  if (!lower) {
    return -1;
  }

  const start = lower.length === 1 && activeIndex >= 0 ? activeIndex : -1;
  for (let step = 0; step < options.length; step += 1) {
    const index = (start + 1 + step) % options.length;
    const option = options[index];
    if (
      option &&
      isEnabled(option) &&
      option.label.toLowerCase().startsWith(lower)
    ) {
      return index;
    }
  }
  return -1;
}

const TYPE_AHEAD_RESET_MS = 500;

const EXIT_MS = 200;
/** Match `--space-4` gap under the shell. */
const GAP_PX = 4;
const VIEWPORT_PAD_PX = 16;
/** Prefer below when at least this many px remain (otherwise flip above). */
const FLIP_THRESHOLD_PX = 160;
/** Above Popover (50); below Tooltip (60). Nested Select-in-Popover must float over its host. */
const Z_INDEX = 55;

type SelectSide = 'below' | 'above';

type Placement = {
  style: CSSProperties;
  side: SelectSide;
};

/**
 * Select — TextInput shell + Ant-like dropdown list.
 * Optional leading icon and clear affix. Whole shell opens (except clear).
 * Escape dismiss is coordinated via the shared dismiss stack (LIFO).
 * Listbox portals to `document.body` so overflow:hidden ancestors cannot clip it.
 */
export function Select({
  options,
  value,
  defaultValue = null,
  onChange,
  placeholder,
  disabled = false,
  invalid = false,
  leadingIcon,
  allowClear = false,
  clearLabel,
  id,
  'aria-label': ariaLabel,
  'aria-labelledby': ariaLabelledBy,
  'aria-describedby': ariaDescribedBy,
  className = '',
}: SelectProps) {
  const dsLabels = useDesignSystemLabels();
  const resolvedPlaceholder = placeholder ?? dsLabels.selectPlaceholder;
  const resolvedClearLabel = clearLabel ?? dsLabels.clear;

  const autoId = useId();
  const triggerId = id ?? autoId;
  const listId = `${triggerId}-list`;
  const shellRef = useRef<HTMLDivElement>(null);
  const listRef = useRef<HTMLUListElement>(null);
  const typeAheadRef = useRef({ buffer: '', timeoutId: 0 });
  const controlled = value !== undefined;
  const [uncontrolled, setUncontrolled] = useState<string | null>(
    defaultValue ?? null,
  );
  const [open, setOpen] = useState(false);
  const [activeIndex, setActiveIndex] = useState(-1);
  const [listNav, setListNav] = useState<'keyboard' | 'pointer'>('pointer');
  const [placement, setPlacement] = useState<Placement | undefined>();
  const { present, state } = usePresence(open, EXIT_MS);
  const current = controlled ? (value ?? null) : uncontrolled;
  const selected = options.find((option) => option.value === current) ?? null;
  const triggerLeading = leadingIcon ?? selected?.leading ?? null;
  const showClear = allowClear && current != null && !disabled;
  const activeOption =
    activeIndex >= 0 && activeIndex < options.length
      ? options[activeIndex]
      : null;
  const activeOptionId =
    open && activeOption ? `${listId}-opt-${activeOption.value}` : undefined;
  const classes = ['ds-select', className].filter(Boolean).join(' ');

  function closeList() {
    setOpen(false);
    setActiveIndex(-1);
    typeAheadRef.current.buffer = '';
    window.clearTimeout(typeAheadRef.current.timeoutId);
  }

  function applyTypeAhead(char: string, searchFromIndex: number = activeIndex) {
    const typeAhead = typeAheadRef.current;
    window.clearTimeout(typeAhead.timeoutId);
    typeAhead.buffer += char;
    typeAhead.timeoutId = window.setTimeout(() => {
      typeAhead.buffer = '';
    }, TYPE_AHEAD_RESET_MS);

    const match = indexForTypeAhead(options, typeAhead.buffer, searchFromIndex);
    setListNav('keyboard');
    if (match >= 0) {
      setActiveIndex(match);
    } else if (!open) {
      setActiveIndex(initialActiveIndex(options, current));
    }
  }

  useDismissLayer(open && !disabled, () => {
    closeList();
  });

  useLayoutEffect(() => {
    if (!present) {
      return;
    }

    function placeList() {
      const shell = shellRef.current;
      if (!shell) {
        return;
      }

      const rect = shell.getBoundingClientRect();
      const width = rect.width;

      let left = rect.left;
      if (left + width > window.innerWidth - VIEWPORT_PAD_PX) {
        left = Math.max(
          VIEWPORT_PAD_PX,
          window.innerWidth - VIEWPORT_PAD_PX - width,
        );
      }
      left = Math.max(VIEWPORT_PAD_PX, left);

      const spaceBelow = window.innerHeight - rect.bottom - GAP_PX;
      const spaceAbove = rect.top - GAP_PX;
      const preferBelow =
        spaceBelow >= FLIP_THRESHOLD_PX || spaceBelow >= spaceAbove;
      const side: SelectSide = preferBelow ? 'below' : 'above';
      const available = preferBelow ? spaceBelow : spaceAbove;
      const maxHeight = Math.max(0, available - VIEWPORT_PAD_PX);

      setPlacement({
        side,
        style: {
          position: 'fixed',
          top: preferBelow ? rect.bottom + GAP_PX : undefined,
          bottom: preferBelow
            ? undefined
            : window.innerHeight - rect.top + GAP_PX,
          left,
          width,
          maxHeight,
          zIndex: Z_INDEX,
        },
      });
    }

    placeList();
    window.addEventListener('resize', placeList);
    window.addEventListener('scroll', placeList, true);
    return () => {
      window.removeEventListener('resize', placeList);
      window.removeEventListener('scroll', placeList, true);
    };
  }, [present]);

  useEffect(() => {
    if (!open) {
      return;
    }

    function onPointerDown(event: MouseEvent) {
      const target = event.target as Node;
      if (
        shellRef.current?.contains(target) ||
        listRef.current?.contains(target)
      ) {
        return;
      }
      closeList();
    }

    document.addEventListener('mousedown', onPointerDown);
    return () => {
      document.removeEventListener('mousedown', onPointerDown);
    };
  }, [open]);

  useEffect(() => {
    if (!open || activeIndex < 0 || listNav !== 'keyboard') {
      return;
    }

    const option = options[activeIndex];
    if (!option) {
      return;
    }

    const node = document.getElementById(`${listId}-opt-${option.value}`);
    node?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  }, [open, activeIndex, listNav, listId, options]);

  useEffect(
    () => () => {
      window.clearTimeout(typeAheadRef.current.timeoutId);
    },
    [],
  );

  function emit(next: string | null) {
    if (!controlled) {
      setUncontrolled(next);
    }
    onChange?.(next);
  }

  function selectOption(next: string) {
    emit(next);
    closeList();
  }

  function openList() {
    if (!disabled) {
      setActiveIndex(initialActiveIndex(options, current));
      setOpen(true);
    }
  }

  function toggleOpen() {
    if (disabled) {
      return;
    }
    setOpen((currentOpen) => {
      const next = !currentOpen;
      if (next) {
        setListNav('pointer');
        setActiveIndex(initialActiveIndex(options, current));
      } else {
        setActiveIndex(-1);
      }
      return next;
    });
  }

  function onShellKeyDown(event: KeyboardEvent<HTMLDivElement>) {
    if (disabled) {
      return;
    }

    if (event.key === 'Tab') {
      closeList();
      return;
    }

    if (!open) {
      if (
        event.key === 'ArrowDown' ||
        event.key === 'ArrowUp' ||
        event.key === 'Enter' ||
        event.key === ' '
      ) {
        event.preventDefault();
        setListNav('keyboard');
        openList();
        return;
      }

      if (isPrintableTypeAheadKey(event)) {
        event.preventDefault();
        setOpen(true);
        applyTypeAhead(event.key, -1);
      }
      return;
    }

    if (event.key === 'Home') {
      event.preventDefault();
      setListNav('keyboard');
      setActiveIndex(firstEnabledIndex(options));
      return;
    }

    if (event.key === 'End') {
      event.preventDefault();
      setListNav('keyboard');
      setActiveIndex(lastEnabledIndex(options));
      return;
    }

    if (isPrintableTypeAheadKey(event)) {
      event.preventDefault();
      applyTypeAhead(event.key);
      return;
    }

    if (event.key === 'ArrowDown') {
      event.preventDefault();
      setListNav('keyboard');
      setActiveIndex((index) => {
        if (index < 0) {
          return firstEnabledIndex(options);
        }
        return nextEnabledIndex(options, index, 1);
      });
      return;
    }

    if (event.key === 'ArrowUp') {
      event.preventDefault();
      setListNav('keyboard');
      setActiveIndex((index) => {
        if (index < 0) {
          return lastEnabledIndex(options);
        }
        return nextEnabledIndex(options, index, -1);
      });
      return;
    }

    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      if (activeOption && isEnabled(activeOption)) {
        selectOption(activeOption.value);
      }
    }
  }

  const listbox =
    present && placement && typeof document !== 'undefined'
      ? createPortal(
          <ul
            ref={listRef}
            id={listId}
            className="ds-select__dropdown"
            role="listbox"
            aria-labelledby={triggerId}
            aria-hidden={open ? undefined : true}
            data-state={state}
            data-side={placement.side}
            data-nav={listNav}
            style={placement.style}
            onMouseEnter={() => setListNav('pointer')}
          >
            {options.map((option, index) => {
              const isSelected = option.value === current;
              const isActive = index === activeIndex;
              return (
                <li key={option.value} role="presentation">
                  <button
                    type="button"
                    id={`${listId}-opt-${option.value}`}
                    className="ds-select__option"
                    role="option"
                    tabIndex={-1}
                    aria-selected={isSelected}
                    disabled={option.disabled || disabled || !open}
                    data-selected={isSelected ? 'true' : 'false'}
                    data-active={isActive ? 'true' : 'false'}
                    onClick={() => selectOption(option.value)}
                    onMouseEnter={() => setListNav('pointer')}
                  >
                    {option.leading ? (
                      <span
                        className="ds-select__option-leading"
                        aria-hidden="true"
                      >
                        {option.leading}
                      </span>
                    ) : null}
                    <span className="ds-select__option-label">
                      {option.label}
                    </span>
                  </button>
                </li>
              );
            })}
          </ul>,
          document.body,
        )
      : null;

  return (
    <div className={classes} {...(disabled ? { inert: true } : {})}>
      <div
        ref={shellRef}
        id={triggerId}
        className="ds-input ds-select__shell"
        role="combobox"
        tabIndex={disabled ? -1 : 0}
        data-disabled={disabled ? 'true' : 'false'}
        data-invalid={invalid ? 'true' : 'false'}
        data-open={open ? 'true' : 'false'}
        aria-label={ariaLabel}
        aria-labelledby={ariaLabelledBy}
        aria-describedby={ariaDescribedBy}
        aria-expanded={open}
        aria-haspopup="listbox"
        aria-controls={present ? listId : undefined}
        aria-activedescendant={activeOptionId}
        aria-invalid={invalid || undefined}
        aria-disabled={disabled || undefined}
        onClick={toggleOpen}
        onKeyDown={onShellKeyDown}
        onBlur={(event) => {
          const related = event.relatedTarget as Node | null;
          if (
            shellRef.current?.contains(related) ||
            listRef.current?.contains(related)
          ) {
            return;
          }
          closeList();
        }}
      >
        {triggerLeading ? (
          <span className="ds-input__leading" aria-hidden="true">
            {triggerLeading}
          </span>
        ) : null}
        <span
          className="ds-select__value"
          data-empty={selected ? 'false' : 'true'}
        >
          {selected ? selected.label : resolvedPlaceholder}
        </span>
        {showClear ? (
          <Tooltip content={resolvedClearLabel}>
            <button
              type="button"
              className="ds-input__affix"
              aria-label={resolvedClearLabel}
              tabIndex={-1}
              onClick={(event) => {
                event.stopPropagation();
                emit(null);
                closeList();
              }}
            >
              <CloseIcon size="sm" aria-hidden="true" />
            </button>
          </Tooltip>
        ) : null}
        <span className="ds-select__arrow" aria-hidden="true">
          <ChevronDownIcon size="sm" />
        </span>
      </div>

      {listbox}
    </div>
  );
}
