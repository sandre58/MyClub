import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { CompositionInboundResolvedGauge } from './CompositionInboundResolvedGauge';

describe('CompositionInboundResolvedGauge', () => {
  it.each([
    {
      toApply: 2,
      blocked: 0,
      word: 'Connues',
      label: '4 équipes connues sur 4',
    },
    {
      toApply: 0,
      blocked: 1,
      word: 'Connues',
      label: '4 équipes connues sur 4',
    },
    {
      toApply: 0,
      blocked: 0,
      word: 'Résolues',
      label: '4 équipes résolues sur 4',
    },
  ])(
    'says $word with $toApply to apply and $blocked blocked',
    ({ toApply, blocked, word, label }) => {
      renderWithI18n(
        <CompositionInboundResolvedGauge
          resolved={4}
          total={4}
          announced={{ toApply, blocked }}
          mode="prep"
        />,
      );
      expect(screen.getByText(word)).toBeInTheDocument();
      expect(screen.getByLabelText(label)).toBeInTheDocument();
    },
  );
});
