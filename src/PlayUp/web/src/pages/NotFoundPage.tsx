import { Button } from '@myclub/design-system';
import { useTranslation } from 'react-i18next';

export function NotFoundPage() {
  const { t } = useTranslation('common');

  return (
    <main id="main" className="shell-page">
      <header className="ds-group">
        <p className="ds-label">{t('notFoundPage.eyebrow')}</p>
        <h1 className="ds-heading">{t('notFoundPage.title')}</h1>
        <p className="ds-body">{t('notFoundPage.lede')}</p>
      </header>
      <p>
        <Button variant="primary" to="/">
          {t('notFoundPage.home')}
        </Button>
      </p>
    </main>
  );
}
