import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import type { MatchResult, MatchResultEntryOptions } from '../../types';
import { MatchResultForm } from './MatchResultForm';

const drawDecides: MatchResultEntryOptions = {
  extraTimeAllowed: true,
  penaltyShootoutAllowed: true,
  shootoutWhen: { goalDifference: 0, exactScore: null },
};

const notPlayedYet: MatchResult = {
  type: 'Played',
  homeGoals: 0,
  awayGoals: 0,
  extraTimePlayed: false,
  shootout: null,
};

function renderForm(
  initial: MatchResult,
  options: MatchResultEntryOptions | null,
) {
  const onSubmit = vi.fn();
  render(
    <MatchResultForm
      homeName="Alpha"
      awayName="Beta"
      initial={initial}
      options={options}
      pending={false}
      submitLabel="Save"
      pendingLabel="Saving"
      hint=""
      onSubmit={onSubmit}
    />,
  );
  return onSubmit;
}

const extraTime = () =>
  screen.queryByRole('switch', { name: 'Prolongation jouée' });
const kicks = (name: string) =>
  screen.queryByLabelText(`${name} — tirs au but`);
const goals = (name: string) => screen.getByLabelText(`${name} — résultat`);

describe('MatchResultForm', () => {
  it('offers neither extra time nor a shootout outside a deciding leg', () => {
    renderForm(notPlayedYet, null);

    expect(extraTime()).not.toBeInTheDocument();
    expect(kicks('Alpha')).not.toBeInTheDocument();
  });

  it('asks for extra time before the shootout on a level tie', async () => {
    const user = userEvent.setup();
    const onSubmit = renderForm(notPlayedYet, drawDecides);

    expect(kicks('Alpha')).not.toBeInTheDocument();
    await user.click(extraTime()!);
    await user.type(kicks('Alpha')!, '5');
    await user.type(kicks('Beta')!, '4');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(onSubmit).toHaveBeenCalledWith({
      type: 'Played',
      homeGoals: 0,
      awayGoals: 0,
      extraTimePlayed: true,
      penaltyShootoutHomeGoals: 5,
      penaltyShootoutAwayGoals: 4,
    });
  });

  it('keeps extra time available when the final score is not level', async () => {
    const user = userEvent.setup();
    const onSubmit = renderForm(notPlayedYet, drawDecides);

    await user.clear(goals('Alpha'));
    await user.type(goals('Alpha'), '2');
    await user.click(extraTime()!);
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(kicks('Alpha')).not.toBeInTheDocument();
    expect(onSubmit).toHaveBeenCalledWith({
      type: 'Played',
      homeGoals: 2,
      awayGoals: 0,
      extraTimePlayed: true,
    });
  });

  it('offers the shootout on the score that levels the aggregate', async () => {
    const user = userEvent.setup();
    renderForm(notPlayedYet, {
      extraTimeAllowed: false,
      penaltyShootoutAllowed: true,
      shootoutWhen: {
        goalDifference: 1,
        exactScore: { homeGoals: 2, awayGoals: 1 },
      },
    });

    await user.clear(goals('Alpha'));
    await user.type(goals('Alpha'), '1');
    expect(kicks('Alpha')).not.toBeInTheDocument();

    await user.clear(goals('Alpha'));
    await user.type(goals('Alpha'), '2');
    await user.clear(goals('Beta'));
    await user.type(goals('Beta'), '1');
    expect(kicks('Alpha')).toBeInTheDocument();
  });

  it('drops a recorded shootout when the corrected score is no longer level', async () => {
    const user = userEvent.setup();
    const onSubmit = renderForm(
      {
        ...notPlayedYet,
        homeGoals: 1,
        awayGoals: 1,
        shootout: { homeGoals: 5, awayGoals: 4 },
      },
      { ...drawDecides, extraTimeAllowed: false },
    );

    await user.clear(goals('Alpha'));
    await user.type(goals('Alpha'), '3');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(onSubmit).toHaveBeenCalledWith({
      type: 'Played',
      homeGoals: 3,
      awayGoals: 1,
      extraTimePlayed: false,
    });
  });

  it('drops the shootout when extra time is switched off', async () => {
    const user = userEvent.setup();
    const onSubmit = renderForm(
      {
        ...notPlayedYet,
        extraTimePlayed: true,
        shootout: { homeGoals: 5, awayGoals: 4 },
      },
      drawDecides,
    );

    await user.click(extraTime()!);
    expect(kicks('Alpha')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(onSubmit).toHaveBeenCalledWith({
      type: 'Played',
      homeGoals: 0,
      awayGoals: 0,
      extraTimePlayed: false,
    });
  });

  it('keeps the result type of a forfeit', async () => {
    const user = userEvent.setup();
    const onSubmit = renderForm(
      { ...notPlayedYet, type: 'Forfeit', homeGoals: 3 },
      drawDecides,
    );

    expect(extraTime()).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(onSubmit).toHaveBeenCalledWith({
      type: 'Forfeit',
      homeGoals: 3,
      awayGoals: 0,
      extraTimePlayed: false,
    });
  });

  it('blocks an equal score on a forfeit correction', async () => {
    const user = userEvent.setup();
    const onSubmit = renderForm(
      { ...notPlayedYet, type: 'Forfeit', homeGoals: 3 },
      drawDecides,
    );

    await user.clear(goals('Alpha'));
    await user.type(goals('Alpha'), '0');
    await user.click(screen.getByRole('button', { name: 'Save' }));

    expect(onSubmit).not.toHaveBeenCalled();
    expect(
      screen.getByText(
        'Un forfait ou un walk-over doit avoir un score inégal.',
      ),
    ).toBeInTheDocument();
  });

  it.each([
    { goalDifference: 1, home: '2', away: '1' },
    { goalDifference: -1, home: '1', away: '2' },
  ])(
    'offers the shootout only on the goal difference $goalDifference',
    async ({ goalDifference, home, away }) => {
      const user = userEvent.setup();
      renderForm(notPlayedYet, {
        extraTimeAllowed: false,
        penaltyShootoutAllowed: true,
        shootoutWhen: { goalDifference, exactScore: null },
      });

      // Mirrored score first: the opposite sign must not open the fields.
      await user.clear(goals('Alpha'));
      await user.type(goals('Alpha'), away);
      await user.clear(goals('Beta'));
      await user.type(goals('Beta'), home);
      expect(kicks('Alpha')).not.toBeInTheDocument();

      await user.clear(goals('Alpha'));
      await user.type(goals('Alpha'), home);
      await user.clear(goals('Beta'));
      await user.type(goals('Beta'), away);
      expect(kicks('Alpha')).toBeInTheDocument();
    },
  );
});
