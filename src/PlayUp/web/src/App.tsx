import { useTranslation } from 'react-i18next';
import { type ComponentType, lazy, Suspense } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import { AppLayout } from './AppLayout';
import { RouteAnnouncer } from './shell/RouteAnnouncer';
import { WaitMark } from './playup-ui/components/WaitMark';
import i18n from './i18n';
import { HomePage } from './pages/HomePage';

function lazyNamedPage<
  Module extends Record<string, ComponentType>,
  Key extends keyof Module & string,
>(loader: () => Promise<Module>, exportName: Key, namespaces: string[] = []) {
  // The page renders once both its code and its translations are there.
  return lazy(async () => {
    const [module] = await Promise.all([
      loader(),
      i18n.loadNamespaces(namespaces),
    ]);
    return { default: module[exportName] };
  });
}

const ClassementsPage = lazyNamedPage(
  () => import('./pages/classements/ClassementsPage'),
  'ClassementsPage',
  ['classements', 'matches', 'structure'],
);
const CompetitionOverviewPage = lazyNamedPage(
  () => import('./pages/competition/CompetitionOverviewPage'),
  'CompetitionOverviewPage',
  ['actions', 'draw', 'overview', 'structure'],
);
const MatchHubPage = lazyNamedPage(
  () => import('./pages/match/MatchHubPage'),
  'MatchHubPage',
  ['matches', 'structure'],
);
const MatchPage = lazyNamedPage(
  () => import('./pages/match/MatchPage'),
  'MatchPage',
  ['matches', 'structure'],
);
const NotFoundPage = lazyNamedPage(
  () => import('./pages/NotFoundPage'),
  'NotFoundPage',
);
const RegulationPage = lazyNamedPage(
  () => import('./pages/regulation/RegulationPage'),
  'RegulationPage',
  ['regulation', 'structure'],
);
const StageMatchesPage = lazyNamedPage(
  () => import('./pages/stage/StageMatchesPage'),
  'StageMatchesPage',
  ['matches', 'structure'],
);
const StageLegacyRedirect = lazyNamedPage(
  () => import('./pages/stage/StageLegacyRedirect'),
  'StageLegacyRedirect',
  ['structure'],
);
const StructurePage = lazyNamedPage(
  () => import('./pages/structure/StructurePage'),
  'StructurePage',
  ['actions', 'draw', 'matches', 'regulation', 'structure', 'teams'],
);
const TeamsPage = lazyNamedPage(
  () => import('./pages/teams/TeamsPage'),
  'TeamsPage',
  ['matches', 'structure', 'teams'],
);

/**
 * Prototyping routes (`/dev/foundations`, `/design-lab`) exist in dev mode, and in
 * builds that set `VITE_PLAYUP_DEV_ROUTES=true` (CI visual baselines). A production
 * build leaves them out: the constant folds to `false` and the dynamic imports are dropped.
 */
const DEV_ROUTES_ENABLED =
  import.meta.env.DEV || import.meta.env.VITE_PLAYUP_DEV_ROUTES === 'true';

const FoundationsPlayground = DEV_ROUTES_ENABLED
  ? lazy(async () => {
      const module = await import('./dev/FoundationsPlayground');
      return { default: module.FoundationsPlayground };
    })
  : null;

const DesignLabPage = DEV_ROUTES_ENABLED
  ? lazy(async () => {
      const module = await import('./design-lab/DesignLabPage');
      return { default: module.DesignLabPage };
    })
  : null;

/**
 * Route table only.
 *
 * `/` and `/competitions` (redirect to Home) are outside AppLayout: Home hub
 * (pre-competition entry). Competition shell starts at `/competitions/:id…`.
 *
 * `/dev/foundations` is outside AppLayout: foundations validation terrain,
 * not organizer chrome. Lazy so Plex and DS CSS stay off the product bundle.
 *
 * `/design-lab` is outside AppLayout too: design-system prototype
 * with static data, own shell, no product surface touched.
 *
 * Nested under AppLayout so Outlet swaps page content while the shell stays.
 * Product pages are lazy-loaded; AppShell wraps Outlet in Suspense.
 * Params (:competitionId, :stageId, :matchId, :entryId) are opaque ids — not business fields.
 */
function RouteFallback() {
  const { t } = useTranslation('common');
  return <WaitMark>{t('loading')}</WaitMark>;
}

export default function App() {
  return (
    <>
      <RouteAnnouncer />
      <Routes>
        {FoundationsPlayground && (
          <Route
            path="/dev/foundations"
            element={
              <Suspense fallback={<RouteFallback />}>
                <FoundationsPlayground />
              </Suspense>
            }
          />
        )}
        {DesignLabPage && (
          <Route
            path="/design-lab"
            element={
              <Suspense fallback={<RouteFallback />}>
                <DesignLabPage />
              </Suspense>
            }
          />
        )}
        <Route path="/" element={<HomePage />} />
        <Route path="/competitions" element={<Navigate to="/" replace />} />
        <Route element={<AppLayout />}>
          <Route
            path="/competitions/:competitionId"
            element={<CompetitionOverviewPage />}
          />
          <Route
            path="/competitions/:competitionId/teams/:entryId"
            element={<TeamsPage />}
          />
          <Route
            path="/competitions/:competitionId/teams"
            element={<TeamsPage />}
          />
          <Route
            path="/competitions/:competitionId/regulation"
            element={<RegulationPage />}
          />
          <Route
            path="/competitions/:competitionId/structure"
            element={<StructurePage />}
          />
          <Route
            path="/competitions/:competitionId/classements"
            element={<ClassementsPage />}
          />
          <Route
            path="/competitions/:competitionId/matches"
            element={<MatchHubPage />}
          />
          <Route
            path="/stages/:stageId/matches"
            element={<StageMatchesPage />}
          />
          <Route path="/stages/:stageId" element={<StageLegacyRedirect />} />
          <Route path="/matches/:matchId" element={<MatchPage />} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Routes>
    </>
  );
}
