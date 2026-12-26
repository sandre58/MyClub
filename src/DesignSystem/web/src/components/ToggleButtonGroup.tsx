import type { KeyboardEvent, ReactNode } from 'react';
import { useRef } from 'react';

export type ToggleButtonOption<T extends string = string> = {
  value: T;
  label: string;
  /** Optional icon or mark before the label. */
  leading?: ReactNode;
  disabled?: boolean;
  /** Accessible name; defaults to label. */
  'aria-label'?: string;
};

export type ToggleButtonGroupProps<T extends string = string> = {
  value: T;
  onChange: (value: T) => void;
  options: readonly ToggleButtonOption<T>[];
  /** Accessible name for the radiogroup. */
  'aria-label'?: string;
  disabled?: boolean;
  className?: string;
};

function isOptionEnabled<T extends string>(
  groupDisabled: boolean,
  option: ToggleButtonOption<T>,
): boolean {
  return !groupDisabled && !option.disabled;
}

function nextEnabledIndex<T extends string>(
  fromIndex: number,
  options: readonly ToggleButtonOption<T>[],
  groupDisabled: boolean,
): number {
  const { length } = options;
  for (let offset = 1; offset <= length; offset += 1) {
    const index = (fromIndex + offset) % length;
    if (isOptionEnabled(groupDisabled, options[index]!)) {
      return index;
    }
  }
  return fromIndex;
}

function previousEnabledIndex<T extends string>(
  fromIndex: number,
  options: readonly ToggleButtonOption<T>[],
  groupDisabled: boolean,
): number {
  const { length } = options;
  for (let offset = 1; offset <= length; offset += 1) {
    const index = (fromIndex - offset + length) % length;
    if (isOptionEnabled(groupDisabled, options[index]!)) {
      return index;
    }
  }
  return fromIndex;
}

function firstEnabledIndex<T extends string>(
  options: readonly ToggleButtonOption<T>[],
  groupDisabled: boolean,
): number {
  return options.findIndex((option) => isOptionEnabled(groupDisabled, option));
}

function lastEnabledIndex<T extends string>(
  options: readonly ToggleButtonOption<T>[],
  groupDisabled: boolean,
): number {
  for (let index = options.length - 1; index >= 0; index -= 1) {
    if (isOptionEnabled(groupDisabled, options[index]!)) {
      return index;
    }
  }
  return -1;
}

/**
 * Exclusive segmented control — role="radiogroup".
 * Presentation only; caller owns the selected value.
 */
export function ToggleButtonGroup<T extends string>({
  value,
  onChange,
  options,
  'aria-label': ariaLabel,
  disabled = false,
  className,
}: ToggleButtonGroupProps<T>) {
  const optionRefs = useRef<Array<HTMLButtonElement | null>>([]);

  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (disabled) {
      return;
    }

    const focusedIndex = optionRefs.current.findIndex(
      (node) => node === document.activeElement,
    );
    const fromIndex =
      focusedIndex >= 0
        ? focusedIndex
        : options.findIndex((option) => option.value === value);

    if (fromIndex < 0) {
      return;
    }

    let targetIndex: number | null = null;

    switch (event.key) {
      case 'ArrowRight':
      case 'ArrowDown':
        targetIndex = nextEnabledIndex(fromIndex, options, disabled);
        break;
      case 'ArrowLeft':
      case 'ArrowUp':
        targetIndex = previousEnabledIndex(fromIndex, options, disabled);
        break;
      case 'Home':
        targetIndex = firstEnabledIndex(options, disabled);
        break;
      case 'End':
        targetIndex = lastEnabledIndex(options, disabled);
        break;
      default:
        return;
    }

    if (targetIndex < 0 || targetIndex === fromIndex) {
      event.preventDefault();
      return;
    }

    const targetOption = options[targetIndex]!;
    if (!isOptionEnabled(disabled, targetOption)) {
      return;
    }

    event.preventDefault();
    onChange(targetOption.value);
    optionRefs.current[targetIndex]?.focus();
  };

  return (
    <div
      className={['ds-toggle-button-group', className]
        .filter(Boolean)
        .join(' ')}
      role="radiogroup"
      aria-label={ariaLabel}
      data-disabled={disabled ? 'true' : 'false'}
      onKeyDown={handleKeyDown}
    >
      {options.map((option, index) => {
        const selected = value === option.value;
        const optionDisabled = disabled || Boolean(option.disabled);
        const tabIndex =
          optionDisabled || !selected ? -1 : 0;
        return (
          <button
            key={option.value}
            ref={(node) => {
              optionRefs.current[index] = node;
            }}
            type="button"
            role="radio"
            tabIndex={tabIndex}
            aria-checked={selected}
            aria-label={option['aria-label'] ?? option.label}
            disabled={optionDisabled}
            className="ds-toggle-button-group__option"
            data-selected={selected ? 'true' : 'false'}
            data-disabled={optionDisabled ? 'true' : 'false'}
            onClick={() => {
              if (!optionDisabled) {
                onChange(option.value);
              }
            }}
          >
            {option.leading ? (
              <span
                className="ds-toggle-button-group__leading"
                aria-hidden="true"
              >
                {option.leading}
              </span>
            ) : null}
            <span className="ds-toggle-button-group__label">
              {option.label}
            </span>
          </button>
        );
      })}
    </div>
  );
}