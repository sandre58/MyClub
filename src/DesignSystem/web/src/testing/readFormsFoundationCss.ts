import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const formsDir = join(
  dirname(fileURLToPath(import.meta.url)),
  '../foundations/forms',
);

/** Same cascade order as `foundations/forms.css` imports. */
export const FORMS_FOUNDATION_SHEETS = [
  'form-stack.css',
  'field.css',
  'input.css',
  'upload.css',
  'input-number.css',
  'switch.css',
  'switch-panel.css',
  'choice-tile.css',
  'toggle-button-group.css',
  'reorder-list.css',
  'form-section.css',
  'form-group.css',
  'select.css',
  'color-picker.css',
] as const;

/** Concatenated form foundation CSS (for contract tests). */
export function readFormsFoundationCss(): string {
  return FORMS_FOUNDATION_SHEETS.map((name) =>
    readFileSync(join(formsDir, name), 'utf8'),
  ).join('\n');
}
