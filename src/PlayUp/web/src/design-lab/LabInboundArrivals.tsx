import { Button, Status, type StatusTone } from '@myclub/design-system';
import { RefreshIcon } from '../playup-ui/icons/contentIcons';
import { TeamCrest } from '../playup-ui/TeamCrest';
import './lab-inbound-arrivals.css';

type InboundArrivalState =
  'waiting' | 'ready' | 'blocked' | 'partial' | 'applied';

const STATE_LABEL: Record<InboundArrivalState, string> = {
  waiting: 'En attente',
  ready: 'Prête',
  blocked: 'Bloquée',
  partial: 'Partielle',
  applied: 'Appliquée',
};

const STATE_TONE: Record<InboundArrivalState, StatusTone> = {
  waiting: 'neutral',
  ready: 'success',
  blocked: 'error',
  partial: 'attention',
  applied: 'neutral',
};

function InboundStateBadge({ state }: { state: InboundArrivalState }) {
  const variant =
    state === 'applied' ? 'plain' : state === 'waiting' ? 'outline' : 'soft';
  const density = state === 'applied' ? 'dense' : 'compact';

  return (
    <Status
      className={[
        'dlab-inbound-state',
        state === 'applied' ? 'dlab-inbound-state--applied' : null,
      ]
        .filter(Boolean)
        .join(' ')}
      density={density}
      variant={variant}
      tone={STATE_TONE[state]}
      shape="rounded"
    >
      {STATE_LABEL[state]}
    </Status>
  );
}

type InboundRowProps = {
  source: string;
  state: InboundArrivalState;
  sentence: string;
  blockedReason?: string;
  includesNote?: string;
  action?: 'apply' | 'correct';
};

function InboundArrivalRow({
  source,
  state,
  sentence,
  blockedReason,
  includesNote,
  action,
}: InboundRowProps) {
  const detail =
    state === 'partial' && blockedReason ? (
      <>
        {sentence}
        <span className="dlab-inbound-row__note">{blockedReason}</span>
      </>
    ) : state === 'blocked' ? (
      <>
        {sentence}
        {action === 'correct' ? (
          <button type="button" className="dlab-inbound-row__inline-link">
            Corriger
          </button>
        ) : null}
      </>
    ) : (
      sentence
    );

  return (
    <li className="dlab-inbound-row">
      <div className="dlab-inbound-row__lead">
        <span className="dlab-inbound-row__source">{source}</span>
        <InboundStateBadge state={state} />
      </div>
      {action === 'apply' ? (
        <div className="dlab-inbound-row__action">
          <Button type="button" variant="secondary" size="sm">
            Appliquer
          </Button>
        </div>
      ) : null}
      <p
        className={[
          'dlab-inbound-row__detail',
          state === 'blocked' ? 'dlab-inbound-row__detail--blocked' : null,
        ]
          .filter(Boolean)
          .join(' ')}
      >
        {detail}
        {includesNote ? (
          <span className="dlab-inbound-row__note">{includesNote}</span>
        ) : null}
      </p>
    </li>
  );
}

function InboundArrivalsList({ rows }: { rows: InboundRowProps[] }) {
  return (
    <ul className="dlab-inbound-list">
      {rows.map((row) => (
        <InboundArrivalRow key={`${row.source}-${row.state}`} {...row} />
      ))}
    </ul>
  );
}

function QualifiersFiction() {
  const slots = [
    { key: 'A1', name: 'Olympique Digne' },
    { key: 'A2', name: 'FC Provence' },
    { key: 'A3', name: '— vide —' },
    { key: 'A4', name: 'AS Menton' },
  ];
  return (
    <div className="dlab-inbound-qualifiers">
      <p className="dlab-inbound-eyebrow">Qualifiés · 8 places</p>
      {slots.map((slot) => (
        <div key={slot.key} className="dlab-inbound-slot">
          <span className="dlab-inbound-slot__key">{slot.key}</span>
          <TeamCrest name={slot.name} size="sm" />
          <span className="dlab-inbound-slot__name">{slot.name}</span>
        </div>
      ))}
    </div>
  );
}

const PREP_ROWS: InboundRowProps[] = [
  {
    source: 'Phase de groupes',
    state: 'waiting',
    sentence: '5 matchs sur 6 joués.',
  },
  {
    source: 'Barrages zone Nord',
    state: 'ready',
    sentence: '8 équipes prêtes à arriver.',
    action: 'apply',
    includesNote: 'inclut aussi Repêchage',
  },
  {
    source: 'Finale régionale',
    state: 'blocked',
    sentence: 'Résultat modifié depuis l’application pour Olympique Digne.',
    action: 'correct',
  },
  {
    source: 'Tableau principal',
    state: 'partial',
    sentence: '3 confrontations sur 4 prêtes.',
    action: 'apply',
    blockedReason:
      '1 confrontation bloquée : score non validé (demi-finale 2).',
  },
  {
    source: 'Qualification nationale',
    state: 'applied',
    sentence: 'Arrivée appliquée le 28 sept.',
  },
];

const LIVE_ROWS: InboundRowProps[] = [
  {
    source: 'Phase de groupes',
    state: 'waiting',
    sentence: 'Phase en cours · 5 matchs sur 6 joués.',
  },
  {
    source: 'Barrages zone Nord',
    state: 'ready',
    sentence: '8 équipes prêtes à arriver.',
    action: 'apply',
  },
  {
    source: 'Finale régionale',
    state: 'blocked',
    sentence: 'Résultat modifié depuis l’application pour Olympique Digne.',
    action: 'correct',
  },
];

function PhaseCard({
  placement,
  rows,
  lifecycle,
}: {
  placement: 'above' | 'below';
  rows: InboundRowProps[];
  lifecycle: 'preparation' | 'live';
}) {
  const inboundBlock = (
    <>
      <p className="dlab-inbound-eyebrow">
        {lifecycle === 'preparation' ? 'Arrivées attendues' : 'Sources amont'}
      </p>
      <InboundArrivalsList rows={rows} />
    </>
  );

  return (
    <article className="dlab-inbound-phase">
      <header className="dlab-inbound-phase__head">
        <h3 className="dlab-inbound-phase__name">
          Phase finale · Poule unique
        </h3>
        <span className="dlab-inbound-phase__meta">
          {lifecycle === 'preparation' ? 'Préparation' : 'En cours'}
        </span>
      </header>
      {placement === 'above' ? inboundBlock : null}
      <QualifiersFiction />
      {placement === 'below' ? inboundBlock : null}
    </article>
  );
}

function PerimeReference() {
  return (
    <div className="dlab-inbound-perime-ref">
      <TeamCrest name="Olympique Digne" size="sm" />
      <span className="dlab-inbound-slot__name">Olympique Digne</span>
      <span className="dlab-inbound-perime-ref__glyph" aria-hidden="true">
        <RefreshIcon size="xs" />
      </span>
      <span className="dlab-inbound-perime-ref__hint">
        Badge équipe « Périmé » (icône seule, ton attention) — à ne pas
        confondre avec l’état d’arrivée amont (libellé texte, ci-dessus).
      </span>
    </div>
  );
}

function AllStatesStrip() {
  const states: InboundArrivalState[] = [
    'waiting',
    'ready',
    'blocked',
    'partial',
    'applied',
  ];
  return (
    <div className="dlab-inbound__badge-strip">
      {states.map((state) => (
        <InboundStateBadge key={state} state={state} />
      ))}
    </div>
  );
}

/**
 * Design Lab — #850 inbound arrivals row pattern (validation mockup).
 */
export function LabInboundArrivals() {
  return (
    <div className="dlab-inbound">
      <header className="dlab-inbound__intro">
        <p className="ds-eyebrow">Compétition · Structure · Issue #850</p>
        <h1 className="dlab-inbound__title">
          Arrivées amont — une ligne par source
        </h1>
        <p className="ds-label">
          Maquette hors produit. Une rangée = phase source + badge d’état +
          phrase courte + au plus une action. Badges d’arrivée en libellé texte
          (<code>Status</code> compact) — distincts du badge équipe « Périmé »
          (icône attention).
        </p>
        <AllStatesStrip />
      </header>

      <section
        id="dlab-inbound-section-prep-a"
        className="dlab-inbound__section"
        aria-labelledby="dlab-inbound-prep-a"
      >
        <h2 id="dlab-inbound-prep-a" className="ds-heading">
          Préparation — variante A (arrivées au-dessus des qualifiés)
        </h2>
        <p className="dlab-inbound__caption">
          Recommandé : l’état amont est lu avant de placer les équipes. Même
          grille en mode préparation et hors préparation.
        </p>
        <div className="dlab-inbound__specimen">
          <PhaseCard
            placement="above"
            rows={PREP_ROWS}
            lifecycle="preparation"
          />
        </div>
      </section>

      <section
        id="dlab-inbound-section-prep-b"
        className="dlab-inbound__section"
        aria-labelledby="dlab-inbound-prep-b"
      >
        <h2 id="dlab-inbound-prep-b" className="ds-heading">
          Préparation — variante B (arrivées sous les qualifiés)
        </h2>
        <p className="dlab-inbound__caption">
          Les places occupent le regard en premier ; les arrivées deviennent une
          file d’attente en bas du panneau.
        </p>
        <div className="dlab-inbound__specimen">
          <PhaseCard
            placement="below"
            rows={PREP_ROWS}
            lifecycle="preparation"
          />
        </div>
      </section>

      <section
        id="dlab-inbound-section-live"
        className="dlab-inbound__section"
        aria-labelledby="dlab-inbound-live"
      >
        <h2 id="dlab-inbound-live" className="ds-heading">
          Hors préparation — liste neutre (ex-bandeau)
        </h2>
        <p className="dlab-inbound__caption">
          Plus de titre d’alarme « Arrivées bloquées » : liste sobre « Sources
          amont » avec les mêmes lignes.
        </p>
        <div className="dlab-inbound__specimen">
          <p className="dlab-inbound-eyebrow">Sources amont · Phase finale</p>
          <ul className="dlab-inbound-list dlab-inbound-list--neutral">
            {LIVE_ROWS.map((row) => (
              <InboundArrivalRow key={row.source} {...row} />
            ))}
          </ul>
        </div>
      </section>

      <section
        id="dlab-inbound-section-mobile"
        className="dlab-inbound__section"
        aria-labelledby="dlab-inbound-mobile"
      >
        <h2 id="dlab-inbound-mobile" className="ds-heading">
          Mobile 390px — variante A
        </h2>
        <p className="dlab-inbound__caption">
          Cadre 390px : action sous le texte sur étroit.
        </p>
        <div className="dlab-inbound__phone-frame">
          <PhaseCard placement="above" rows={LIVE_ROWS} lifecycle="live" />
        </div>
      </section>

      <section
        id="dlab-inbound-section-badges"
        className="dlab-inbound__section"
        aria-labelledby="dlab-inbound-badges-heading"
      >
        <h2 id="dlab-inbound-badges-heading" className="ds-heading">
          Badges d&apos;état + référence Périmé
        </h2>
        <p className="dlab-inbound__caption">
          Bandeau des cinq états d&apos;arrivée et contraste avec le badge
          fraîcheur équipe.
        </p>
        <div className="dlab-inbound__specimen">
          <p className="dlab-inbound-eyebrow">États d&apos;arrivée amont</p>
          <AllStatesStrip />
          <div className="dlab-inbound__specimen-gap">
            <PerimeReference />
          </div>
        </div>
      </section>
    </div>
  );
}
