import { useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';

/**
 * Reads the new page title to screen readers after a client-side navigation.
 * Mounted once above the routes, so the live region outlives every page.
 */
export function RouteAnnouncer() {
  const { pathname } = useLocation();
  const [message, setMessage] = useState('');
  const initialPath = useRef(pathname);
  const navigated = useRef(false);

  useEffect(() => {
    if (pathname !== initialPath.current) {
      navigated.current = true;
    }
  }, [pathname]);

  useEffect(() => {
    const observer = new MutationObserver(() => {
      if (navigated.current) {
        setMessage(document.title);
      }
    });
    observer.observe(document.head, {
      subtree: true,
      childList: true,
      characterData: true,
    });
    return () => observer.disconnect();
  }, []);

  return (
    <div className="ds-visually-hidden" aria-live="polite" aria-atomic="true">
      {message}
    </div>
  );
}
