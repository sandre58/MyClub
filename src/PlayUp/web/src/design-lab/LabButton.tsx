import {
  Button,
  Tooltip,
  CheckIcon,
  CloseIcon,
  ChevronLeftIcon,
  TrashIcon,
} from '@myclub/design-system';
import { PencilIcon } from '../playup-ui/icons/contentIcons';

/**
 * Design Lab — Button specimens (variants, sizes, icon toolbars, pending).
 */
export function LabButton() {
  return (
    <div className="dlab-button">
      <header className="dlab-button__intro">
        <p className="ds-eyebrow">Design System</p>
        <h1 className="dlab-button__title">Button</h1>
        <p className="dlab-button__lede">
          Thin React wrapper over <code>.ds-btn</code> — same classes as
          product, plus pending (spinner + label). One primary per region;
          destructive is not a red primary.
        </p>
      </header>

      <section className="ds-panel dlab-button__panel" aria-label="Labels">
        <h2 className="dlab-form__panel-title">Icon + label</h2>
        <div className="dlab-button__row">
          <Button variant="primary" icon={<CheckIcon size="sm" />}>
            Record result
          </Button>
          <Button variant="secondary" icon={<CloseIcon size="sm" />}>
            Later
          </Button>
          <Button variant="ghost" icon={<ChevronLeftIcon size="sm" />}>
            Back
          </Button>
          <Tooltip content="Close">
            <Button iconOnly aria-label="Close">
              <CloseIcon />
            </Button>
          </Tooltip>
        </div>
      </section>

      <section
        className="ds-panel dlab-button__panel"
        aria-label="Compact toolbars"
      >
        <h2 className="dlab-form__panel-title">Icon toolbars</h2>
        <p className="dlab-form__hint">
          Compact row actions on tiles and lists.
        </p>
        <div className="ds-icon-toolbar dlab-button__row">
          <Tooltip content="Edit">
            <Button
              variant="ghost"
              iconOnly
              iconDensity="compact"
              aria-label="Edit"
            >
              <PencilIcon size="sm" />
            </Button>
          </Tooltip>
          <Tooltip content="Delete">
            <Button
              variant="ghost"
              iconOnly
              iconDensity="compact"
              aria-label="Delete"
            >
              <TrashIcon size="sm" />
            </Button>
          </Tooltip>
        </div>
        <p className="dlab-form__hint">
          Extra-compact (20px) — freshness badges and dense rows.
        </p>
        <div className="ds-icon-toolbar dlab-button__row">
          <Button
            variant="ghost"
            iconOnly
            iconDensity="xs"
            aria-label="Ghost xs"
          >
            <PencilIcon size="xs" />
          </Button>
          <Button
            variant="attention"
            iconOnly
            iconDensity="xs"
            aria-label="Attention xs"
          >
            <PencilIcon size="xs" />
          </Button>
          <Button
            variant="destructive"
            iconOnly
            iconDensity="xs"
            aria-label="Destructive xs"
          >
            <TrashIcon size="xs" />
          </Button>
        </div>
        <p className="dlab-form__hint">
          Inline commit pair — brand ink affirm, quieter dismiss (no primary
          fill).
        </p>
        <div className="ds-icon-toolbar dlab-button__row">
          <Button
            variant="ghost"
            iconOnly
            iconDensity="compact"
            iconTone="affirm"
            aria-label="Save"
          >
            <CheckIcon size="sm" />
          </Button>
          <Button
            variant="ghost"
            iconOnly
            iconDensity="compact"
            iconTone="dismiss"
            aria-label="Cancel"
          >
            <CloseIcon size="sm" />
          </Button>
        </div>
      </section>

      <section
        className="ds-panel dlab-button__panel"
        aria-label="Destructive and size"
      >
        <h2 className="dlab-form__panel-title">Destructive · dense</h2>
        <div className="dlab-button__row">
          <Button variant="destructive" icon={<TrashIcon size="sm" />}>
            Remove team
          </Button>
          <Button variant="ghost" icon={<CloseIcon size="sm" />}>
            Cancel
          </Button>
          <Button variant="secondary" size="sm">
            Secondary sm
          </Button>
          <Button variant="secondary" size="xs" icon={<CheckIcon size="sm" />}>
            Secondary xs
          </Button>
        </div>
      </section>

      <section className="ds-panel dlab-button__panel" aria-label="Pending">
        <h2 className="dlab-form__panel-title">Pending mutation</h2>
        <div className="dlab-button__row">
          <Button variant="primary" pending pendingLabel="Saving…">
            Save
          </Button>
          <Button variant="primary" icon={<CheckIcon size="sm" />} pending>
            Submit
          </Button>
        </div>
        <p className="dlab-form__hint">
          Spinner uses <code>.ds-spinner</code>; control stays disabled with{' '}
          <code>aria-busy</code>.
        </p>
      </section>
    </div>
  );
}
