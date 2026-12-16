import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import {
  declaredCustomProperties,
  designSystemSrc,
  listCssFiles,
} from '@myclub/design-system/testing';

/*
 * Play'Up stylesheets against the design-system focus and scrollbar
 * contracts (the design-system package checks its own CSS).
 */

const appSrc = dirname(fileURLToPath(import.meta.url));

describe("Play'Up styles — focus contract", () => {
  it('keeps page-local scroll-safe hosts from resetting ds-scroll-safe margin and padding', () => {
    const structureDialogs = readFileSync(
      join(appSrc, 'pages/structure/structure-dialogs.css'),
      'utf8',
    );
    const structureComposition = readFileSync(
      join(appSrc, 'pages/structure/structure-composition.css'),
      'utf8',
    );

    for (const selector of [
      'structure-qualification__list',
      'structure-qualification__place-map',
    ]) {
      expect(structureDialogs).toMatch(
        new RegExp(
          `\\.${selector}\\.ds-scroll-safe\\s*\\{[^}]*margin:\\s*calc\\(-1 \\* var\\(--focus-ring-extent\\)\\)`,
        ),
      );
      expect(structureDialogs).toMatch(
        new RegExp(
          `\\.${selector}\\.ds-scroll-safe\\s*\\{[^}]*padding:\\s*var\\(--focus-ring-extent\\)`,
        ),
      );
    }

    expect(structureComposition).toMatch(
      /\.structure-composition__list\.ds-scroll-safe\s*\{[\s\S]*--focus-ring-extent/,
    );

    const teamsCss = readFileSync(
      join(appSrc, 'pages/teams/teams.css'),
      'utf8',
    );
    expect(teamsCss).not.toMatch(
      /\.teams-drawer\s*\{[^}]*padding:\s*var\(--focus-ring-extent\)/,
    );
    expect(teamsCss).toMatch(
      /\.teams-drawer__body\.ds-scroll-safe\s*\{[^}]*margin:\s*calc\(-1 \* var\(--focus-ring-extent\)\)/,
    );
  });

  it('references only focus custom properties the design system or app defines', () => {
    const defined = declaredCustomProperties([
      ...listCssFiles(designSystemSrc),
      ...listCssFiles(appSrc),
    ]);
    for (const file of listCssFiles(appSrc)) {
      const content = readFileSync(file, 'utf8');
      for (const match of content.matchAll(/var\(\s*(--[^),\s]+)/g)) {
        if (match[1].includes('focus')) {
          expect(defined.has(match[1]), `${match[1]} in ${file}`).toBe(true);
        }
      }
    }
  });
});

describe("Play'Up styles — scrollbars contract", () => {
  it('does not use page-local scrollbar-width or scrollbar-color', () => {
    for (const file of listCssFiles(join(appSrc, 'pages'))) {
      const content = readFileSync(file, 'utf8');
      expect(content, file).not.toMatch(/scrollbar-width:/);
      expect(content, file).not.toMatch(/scrollbar-color:/);
    }
  });
});
