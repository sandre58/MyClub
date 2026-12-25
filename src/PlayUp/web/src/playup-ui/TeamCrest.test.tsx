import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { TeamCrest } from './TeamCrest';

describe('TeamCrest', () => {
  it('renders logo image with native lazy loading when logoMediaId is set', () => {
    const { container } = render(
      <TeamCrest
        name="Paris Saint-Germain"
        logoMediaId="aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"
      />,
    );

    const image = container.querySelector('img');
    expect(image).not.toBeNull();
    expect(image).toHaveAttribute('loading', 'lazy');
    expect(image).toHaveAttribute(
      'src',
      '/api/media/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa/content',
    );
  });

  it('renders placeholder crest when logoMediaId is absent', () => {
    const { container } = render(<TeamCrest name="Paris Saint-Germain" />);

    expect(screen.queryByRole('img')).toBeNull();
    expect(container.querySelector('.team-crest__initial')).toHaveTextContent(
      'PS',
    );
  });

  it('falls back to the letter crest with the team color when the logo fails to load', () => {
    const { container } = render(
      <TeamCrest
        name="Paris Saint-Germain"
        logoMediaId="aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"
        primaryColor="#004170"
      />,
    );

    fireEvent.error(container.querySelector('img')!);

    expect(container.querySelector('img')).toBeNull();
    expect(container.querySelector('.team-crest__initial')).toHaveTextContent(
      'PS',
    );
    expect(
      container
        .querySelector<HTMLElement>('.team-crest')!
        .style.getPropertyValue('--team-crest-fill'),
    ).toBe('#004170');
  });

  it('tries a new logoMediaId after a failure', () => {
    const { container, rerender } = render(
      <TeamCrest
        name="Paris Saint-Germain"
        logoMediaId="aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"
      />,
    );
    fireEvent.error(container.querySelector('img')!);

    rerender(
      <TeamCrest
        name="Paris Saint-Germain"
        logoMediaId="bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"
      />,
    );

    expect(container.querySelector('img')).toHaveAttribute(
      'src',
      '/api/media/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb/content',
    );
  });
});
