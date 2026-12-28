import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { I18nTestProvider } from '../test/renderWithI18n';
import { FoundationsPlayground } from './FoundationsPlayground';
import '../playup.css';

const designSystemBaseCss = readFileSync(
  join(
    dirname(fileURLToPath(import.meta.url)),
    '../../../../DesignSystem/web/src/foundations/base.css',
  ),
  'utf8',
);

describe('FoundationsPlayground shell rail specimen', () => {
  it('marks rail navigation with shell link semantics and on-chrome labels', () => {
    render(
      <MemoryRouter>
        <I18nTestProvider>
          <FoundationsPlayground />
        </I18nTestProvider>
      </MemoryRouter>,
    );

    const link = screen.getByRole('link', { name: /Vue d/ });
    expect(link).toHaveClass('ds-shell-rail__link');
    expect(link.querySelector('.ds-shell-rail__label')).toBeInTheDocument();
  });

  it('does not recolor shell rail links with playground content ink', () => {
    expect(designSystemBaseCss).toMatch(
      /\.ds-preview a:[\s\S]*?:not\(\.ds-shell-rail__link\)/,
    );
  });
});
