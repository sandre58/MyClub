import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { StructureOperationalIssueBanner } from './StructureOperationalIssueBanner';

describe('SameSourcePair banner', () => {
  it('shows the non-blocking warning for a round-1 pair from the same group', () => {
    render(<StructureOperationalIssueBanner codes={['SameSourcePair']} />);

    const status = screen.getByRole('status');
    expect(status).toHaveAttribute('data-kind', 'attention');
    expect(status).toHaveTextContent(
      'Deux équipes du même groupe se rencontrent au tour 1',
    );
    expect(screen.queryByRole('alert')).toBeNull();
  });
});
