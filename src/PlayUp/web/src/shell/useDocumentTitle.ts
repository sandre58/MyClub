import { useEffect } from 'react';

const APP_NAME = 'Play’Up';

/**
 * Sets the browser tab title, most specific part first. Pass `null` while the
 * page is still unknown to keep the previous title.
 */
export function useDocumentTitle(
  parts: readonly (string | undefined)[] | null,
) {
  const title = parts ? [...parts, APP_NAME].filter(Boolean).join(' · ') : null;

  useEffect(() => {
    if (title) {
      document.title = title;
    }
  }, [title]);
}
