import { Children, cloneElement, isValidElement, type ReactNode } from 'react';

export type FieldMessageTone = 'hint' | 'warning' | 'error';

export type FieldWidth = 'full' | 'sm' | 'md' | 'lg';

export type FieldProps = {
  label: string;
  htmlFor?: string;
  required?: boolean;
  counter?: string;
  message?: string;
  className?: string;
  messageTone?: FieldMessageTone;
  /** Constrain control width (e.g. short name). Default full. */
  width?: FieldWidth;
  children: ReactNode;
};

type AriaReferenceProps = {
  'aria-labelledby'?: string;
  'aria-describedby'?: string;
};

function mergeAriaIds(
  existing: string | undefined,
  added: string | undefined,
): string | undefined {
  if (!added) {
    return existing;
  }
  if (!existing) {
    return added;
  }
  const ids = new Set(
    `${existing} ${added}`.split(/\s+/).filter((id) => id.length > 0),
  );
  const merged = [...ids].join(' ');
  return merged.length > 0 ? merged : undefined;
}

function focusControlById(id: string) {
  const el = document.getElementById(id);
  if (el instanceof HTMLElement) {
    el.focus();
  }
}

type ControlElementProps = AriaReferenceProps & { id?: string };

function wireControlChildren(
  children: ReactNode,
  htmlFor: string,
  labelId: string,
  messageId: string | undefined,
): ReactNode {
  const items = Children.toArray(children);
  const idMatch = items.findIndex(
    (child) =>
      isValidElement<ControlElementProps>(child) && child.props.id === htmlFor,
  );
  const enhanceIndex =
    idMatch >= 0
      ? idMatch
      : items.length === 1 && isValidElement(items[0])
        ? 0
        : -1;

  if (enhanceIndex < 0) {
    return children;
  }

  return items.map((child, index) => {
    if (index !== enhanceIndex || !isValidElement<AriaReferenceProps>(child)) {
      return child;
    }
    return cloneElement(child, {
      'aria-labelledby': mergeAriaIds(child.props['aria-labelledby'], labelId),
      'aria-describedby': mergeAriaIds(
        child.props['aria-describedby'],
        messageId,
      ),
    });
  });
}

/**
 * Form field chrome — label row (optional counter) + control + message.
 * Does not own input state.
 */
export function Field({
  label,
  htmlFor,
  required = false,
  counter,
  message,
  className = '',
  messageTone = 'hint',
  width = 'full',
  children,
}: FieldProps) {
  const hasMessage = Boolean(message);
  const invalid = messageTone === 'error' && hasMessage;
  const classes = ['ds-field', className].filter(Boolean).join(' ');
  const labelId = htmlFor ? `${htmlFor}-field-label` : undefined;
  const messageId =
    hasMessage && htmlFor ? `${htmlFor}-field-message` : undefined;

  const control =
    htmlFor && labelId
      ? wireControlChildren(children, htmlFor, labelId, messageId)
      : children;

  return (
    <div
      className={classes}
      data-invalid={invalid ? 'true' : 'false'}
      data-tone={hasMessage ? messageTone : undefined}
      data-width={width === 'full' ? undefined : width}
    >
      <div className="ds-field__label-row">
        <label
          className="ds-field__label"
          id={labelId}
          htmlFor={htmlFor}
          onClick={
            htmlFor
              ? () => {
                  focusControlById(htmlFor);
                }
              : undefined
          }
        >
          {label}
          {required ? (
            <span className="ds-field__required" aria-hidden="true">
              {' '}
              *
            </span>
          ) : null}
        </label>
        {counter ? (
          <span className="ds-field__counter" aria-hidden="true">
            {counter}
          </span>
        ) : null}
      </div>
      {control}
      {message ? (
        <p
          id={messageId}
          className={`ds-field__message ds-field__message--${messageTone}`}
          role={messageTone === 'error' ? 'alert' : 'status'}
        >
          {message}
        </p>
      ) : null}
    </div>
  );
}
