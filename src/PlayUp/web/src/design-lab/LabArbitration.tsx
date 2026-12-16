import {
  useLayoutEffect,
  useRef,
  useState,
  type CSSProperties,
  type ReactNode,
} from 'react';
import {
  Chip,
  contrastRatio,
  cssColorToHex,
  formatOklch,
  oklchToHex,
  Switch,
  TextInput,
  TextLink,
  type Oklch,
} from '@myclub/design-system';

/*
 * Design Lab — arbitration board for the visual refresh (brand blue, radii).
 * Candidates are applied to scoped `.ds-root` previews only: the product
 * theme does not change until a candidate is chosen and moved into
 * app-theme/palettes (brand) or the design-system geometry tokens (radii).
 */

type Theme = 'light' | 'dark';

type BrandRoles = {
  brand: Oklch;
  brandHover: Oklch;
  fill: Oklch;
  fillHover: Oklch;
};

type BrandCandidate = {
  key: string;
  label: string;
  note: string;
  /** Undefined = current Play'Up theme, no override. */
  roles?: Record<Theme, BrandRoles>;
};

const ok = (l: number, c: number, h: number): Oklch => ({ l, c, h });

const BRAND_CANDIDATES: BrandCandidate[] = [
  {
    key: 'current',
    label: 'Actuel',
    note: 'Slate : texte et remplissage ≈ oklch(52 % 0.16 256).',
  },
  {
    key: 'a',
    label: 'A — piste du plan',
    note: 'oklch(55 % 0.17 255) partout. Plus lumineux, mais le texte de marque passe sous 4.5:1 sur le canvas clair.',
    roles: {
      light: {
        brand: ok(0.55, 0.17, 255),
        brandHover: ok(0.5, 0.17, 255),
        fill: ok(0.55, 0.17, 255),
        fillHover: ok(0.5, 0.17, 255),
      },
      dark: {
        brand: ok(0.72, 0.13, 255),
        brandHover: ok(0.78, 0.11, 255),
        fill: ok(0.55, 0.17, 255),
        fillHover: ok(0.5, 0.17, 255),
      },
    },
  },
  {
    key: 'b',
    label: 'B — vif, AA',
    note: 'Remplissage oklch(55 % 0.17 255) (boutons plus vifs), texte et liens oklch(50 % 0.17 255) : tout ≥ 4.5:1.',
    roles: {
      light: {
        brand: ok(0.5, 0.17, 255),
        brandHover: ok(0.45, 0.16, 255),
        fill: ok(0.55, 0.17, 255),
        fillHover: ok(0.5, 0.17, 255),
      },
      dark: {
        brand: ok(0.74, 0.12, 255),
        brandHover: ok(0.8, 0.1, 255),
        fill: ok(0.52, 0.16, 255),
        fillHover: ok(0.48, 0.15, 255),
      },
    },
  },
];

function brandStyle(roles?: BrandRoles): CSSProperties | undefined {
  if (!roles) {
    return undefined;
  }
  return {
    '--primitive-brand': formatOklch(roles.brand),
    '--primitive-brand-hover': formatOklch(roles.brandHover),
    '--primitive-brand-fill': formatOklch(roles.fill),
    '--primitive-brand-fill-hover': formatOklch(roles.fillHover),
    '--primitive-focus': formatOklch(roles.brand),
  } as CSSProperties;
}

type Ratio = { label: string; value: number };

/** Reads the resolved primitives of a preview root and measures WCAG pairs. */
function useBrandRatios(roles?: BrandRoles) {
  const ref = useRef<HTMLDivElement>(null);
  const [ratios, setRatios] = useState<Ratio[]>([]);

  useLayoutEffect(() => {
    const root = ref.current;
    if (!root) {
      return;
    }
    const style = getComputedStyle(root);
    const read = (name: string): string =>
      cssColorToHex(style.getPropertyValue(name)) ?? '#000000';
    const brand = roles ? oklchToHex(roles.brand) : read('--primitive-brand');
    const fill = roles
      ? oklchToHex(roles.fill)
      : read('--primitive-brand-fill');
    const fillHover = roles
      ? oklchToHex(roles.fillHover)
      : read('--primitive-brand-fill-hover');
    const onBrand = read('--primitive-on-brand');
    const pairs: Array<[string, string, string]> = [
      ['Lien / canvas', brand, read('--primitive-canvas')],
      ['Lien / surface 2', brand, read('--primitive-surface-secondary')],
      ['Bouton', onBrand, fill],
      ['Bouton survol', onBrand, fillHover],
    ];
    setRatios(
      pairs.map(([label, fg, bg]) => ({
        label,
        value: contrastRatio(fg, bg) ?? 0,
      })),
    );
  }, [roles]);

  return { ref, ratios };
}

function RatioList({ ratios }: { ratios: Ratio[] }) {
  return (
    <ul className="dlab-arb__ratios">
      {ratios.map((ratio) => (
        <li
          key={ratio.label}
          data-pass={ratio.value >= 4.5 ? 'true' : 'false'}
          className="ds-num"
        >
          <span>{ratio.label}</span>
          <span>
            {ratio.value.toFixed(2)}:1 {ratio.value >= 4.5 ? '✓' : '✗'}
          </span>
        </li>
      ))}
    </ul>
  );
}

function ControlsSpecimen() {
  const [on, setOn] = useState(true);
  return (
    <div className="dlab-arb__specimen">
      <div className="dlab-arb__row">
        <button type="button" className="ds-btn ds-btn--primary">
          Démarrer la compétition
        </button>
        <button type="button" className="ds-btn ds-btn--secondary">
          Annuler
        </button>
      </div>
      <div className="dlab-arb__row">
        <TextLink to="#arbitrage">Voir le classement</TextLink>
        <Chip tone="accent">Poule A</Chip>
        <Switch checked={on} onChange={setOn} label="Match retour" />
      </div>
    </div>
  );
}

function BrandPreview({
  candidate,
  theme,
}: {
  candidate: BrandCandidate;
  theme: Theme;
}) {
  const roles = candidate.roles?.[theme];
  const { ref, ratios } = useBrandRatios(roles);
  return (
    <div
      ref={ref}
      className="ds-root dlab-scrollbar-theme dlab-arb__preview"
      data-theme={theme}
      data-palette="slate"
      data-density="standard"
      style={brandStyle(roles)}
    >
      <p className="ds-eyebrow dlab-scrollbar-theme__label">
        {theme === 'light' ? 'Clair' : 'Sombre'}
      </p>
      <ControlsSpecimen />
      <RatioList ratios={ratios} />
    </div>
  );
}

function Board({
  title,
  note,
  children,
}: {
  title: string;
  note: ReactNode;
  children: ReactNode;
}) {
  return (
    <section className="ds-panel dlab-toast__panel" aria-label={title}>
      <h2 className="dlab-form__panel-title">{title}</h2>
      <p className="dlab-arb__note">{note}</p>
      {children}
    </section>
  );
}

const RADIUS_CANDIDATES = [
  { key: 'current', label: 'Actuel — 4 / 6 px', style: undefined },
  {
    key: 'soft',
    label: 'Proposé — 6 / 8 px',
    style: {
      '--radius-control': '6px',
      '--radius-panel': '8px',
    } as CSSProperties,
  },
];

export function LabArbitration() {
  return (
    <>
      <Board
        title="Bleu de marque Play'Up"
        note="Chaque candidat surcharge seulement les primitives de marque du thème Play'Up. Ratios WCAG mesurés sur le rendu (texte ≥ 4.5:1)."
      >
        <div className="dlab-arb__grid">
          {BRAND_CANDIDATES.map((candidate) => (
            <article key={candidate.key} className="dlab-arb__candidate">
              <h3 className="dlab-arb__candidate-title">{candidate.label}</h3>
              <p className="dlab-arb__note">{candidate.note}</p>
              <BrandPreview candidate={candidate} theme="light" />
              <BrandPreview candidate={candidate} theme="dark" />
            </article>
          ))}
        </div>
      </Board>

      <Board
        title="Rayons (design system)"
        note="--radius-control (boutons, champs, puces) et --radius-panel (panneaux, dialogues). Les pastilles restent en --radius-round."
      >
        <div className="dlab-scrollbar-pair">
          {RADIUS_CANDIDATES.map((candidate) => (
            <div
              key={candidate.key}
              className="ds-root dlab-scrollbar-theme"
              data-palette="slate"
              data-density="standard"
              style={candidate.style}
            >
              <p className="ds-eyebrow dlab-scrollbar-theme__label">
                {candidate.label}
              </p>
              <div className="ds-panel dlab-arb__panel">
                <ControlsSpecimen />
                <TextInput
                  aria-label="Nom de la compétition"
                  defaultValue="Coupe régionale U13"
                />
              </div>
            </div>
          ))}
        </div>
      </Board>
    </>
  );
}
