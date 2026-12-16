import { useTranslation } from 'react-i18next';
import { PlayUpLockupMark } from '../PlayUpLockupMark';
import { PlayUpWordmark } from '../PlayUpWordmark';

/**
 * Home brand block — lockup raster (mark + wordmark) + tagline HTML.
 */
export function HomeBrand({ lede }: { lede?: string }) {
  const { t } = useTranslation('home');

  return (
    <header className="pu-home__brand">
      <div className="pu-home__lockup">
        <div className="pu-home__mark-row">
          <div className="pu-home__mark-slot">
            <PlayUpLockupMark />
          </div>
          <div className="pu-home__lockup-copy">
            <h1 className="pu-home__wordmark-heading">
              <PlayUpWordmark surface="home" className="pu-home__wordmark" />
            </h1>
            <p className="pu-home__tagline">{t('tagline')}</p>
          </div>
        </div>
      </div>
      {lede ? <p className="pu-home__lede">{lede}</p> : null}
    </header>
  );
}
