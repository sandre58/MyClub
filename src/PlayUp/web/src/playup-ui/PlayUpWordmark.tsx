/**
 * Play'Up wordmark — Home and chrome rasters.
 *
 * `home` swaps light/dark assets via CSS when `data-theme` changes
 * (applyTheme remains the sole DOM authority — no React theme prop).
 */
export function PlayUpWordmark({
  className,
  surface = 'chrome',
}: {
  className?: string;
  surface?: 'chrome' | 'home';
}) {
  if (surface === 'home') {
    return (
      // The wrapper carries the name: each theme hides one of the two images.
      <span
        role="img"
        aria-label="Play’Up"
        className={['pu-lockup-wordmark-pair', className]
          .filter(Boolean)
          .join(' ')}
      >
        <img
          className="pu-lockup-wordmark pu-lockup-wordmark--on-light"
          src="/brand/accueil-wordmark.png"
          alt=""
          width={406}
          height={112}
          draggable={false}
        />
        <img
          className="pu-lockup-wordmark pu-lockup-wordmark--on-dark"
          src="/brand/accueil-wordmark-on-chrome.png"
          alt=""
          width={406}
          height={112}
          draggable={false}
        />
      </span>
    );
  }

  return (
    <img
      className={['pu-lockup-wordmark', className].filter(Boolean).join(' ')}
      src="/brand/accueil-wordmark-on-chrome.png"
      alt=""
      width={406}
      height={112}
      draggable={false}
    />
  );
}
