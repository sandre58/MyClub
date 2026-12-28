import { expect, type Page, test } from '@playwright/test';

/**
 * Visual baselines for the design surfaces (no Host).
 * Linux snapshots only — same Chromium as CI (`playwright install --with-deps chromium`).
 * Regenerate: docs/audit/critical-paths.md
 */

async function settleVisualSurface(page: Page): Promise<void> {
  await page.addStyleTag({
    content: `
      *, *::before, *::after {
        animation: none !important;
        transition: none !important;
        caret-color: transparent !important;
        scroll-behavior: auto !important;
      }
      * { scrollbar-width: none !important; }
      *::-webkit-scrollbar { display: none !important; }
    `,
  });

  await page.evaluate(async () => {
    await document.fonts.ready;
    await document.fonts.load('400 16px "IBM Plex Sans"');
    await document.fonts.load('600 16px "IBM Plex Sans"');
    await document.fonts.load('700 16px "IBM Plex Sans"');
    await Promise.all(
      [...document.images].map(async (img) => {
        if (img.complete && img.naturalWidth > 0) {
          return;
        }
        try {
          await img.decode();
        } catch {
          // Broken or empty images stay as painted.
        }
      }),
    );
    if (document.activeElement instanceof HTMLElement) {
      document.activeElement.blur();
    }
  });
}

async function withThemePreference(
  page: Page,
  preference: 'light' | 'dark',
): Promise<void> {
  await page.addInitScript((next) => {
    window.localStorage.setItem('playup:theme', next);
  }, preference);
}

async function openDesignLabSurface(
  page: Page,
  surface: 'overview' | 'form' | 'dialog',
  preference: 'light' | 'dark',
): Promise<void> {
  await withThemePreference(page, preference);
  await page.goto('/design-lab');
  await expect(page.getByText('Design Lab', { exact: true })).toBeVisible();
  if (surface === 'overview') {
    await expect(page.locator('[data-nav-ready="true"]')).toBeVisible();
    await expect(page.getByText('Où en est-on ?')).toBeVisible();
    return;
  }

  const label = surface === 'form' ? 'Form' : 'Dialog';
  await page.getByRole('button', { name: label, exact: true }).click();
  await expect(
    page.locator(`[data-visual-surface="${surface}"]`),
  ).toBeVisible();
}

test.describe('Visual baselines', () => {
  test('design-lab', async ({ page }) => {
    await openDesignLabSurface(page, 'overview', 'light');
    await settleVisualSurface(page);

    await expect(page).toHaveScreenshot('design-lab.png', {
      mask: [page.locator('.pu-live-dot')],
    });
  });

  test('design-lab — dark overview', async ({ page }) => {
    await openDesignLabSurface(page, 'overview', 'dark');
    await settleVisualSurface(page);

    await expect(page).toHaveScreenshot('design-lab-dark.png', {
      mask: [page.locator('.pu-live-dot')],
    });
  });

  test('design-lab — form light', async ({ page }) => {
    await openDesignLabSurface(page, 'form', 'light');
    await settleVisualSurface(page);

    await expect(page).toHaveScreenshot('design-lab-form-light.png', {
      mask: [page.locator('.pu-live-dot')],
    });
  });

  test('design-lab — form dark', async ({ page }) => {
    await openDesignLabSurface(page, 'form', 'dark');
    await settleVisualSurface(page);

    await expect(page).toHaveScreenshot('design-lab-form-dark.png', {
      mask: [page.locator('.pu-live-dot')],
    });
  });

  test('design-lab — dialog light', async ({ page }) => {
    await openDesignLabSurface(page, 'dialog', 'light');
    await settleVisualSurface(page);

    await expect(page).toHaveScreenshot('design-lab-dialog-light.png', {
      mask: [page.locator('.pu-live-dot')],
    });
  });

  test('design-lab — dialog dark', async ({ page }) => {
    await openDesignLabSurface(page, 'dialog', 'dark');
    await settleVisualSurface(page);

    await expect(page).toHaveScreenshot('design-lab-dialog-dark.png', {
      mask: [page.locator('.pu-live-dot')],
    });
  });

  test('foundations', async ({ page }) => {
    await withThemePreference(page, 'light');
    await page.goto('/dev/foundations');
    await expect(
      page.getByRole('heading', { name: /lockup Accueil/ }),
    ).toBeVisible();
    await settleVisualSurface(page);

    await expect(page).toHaveScreenshot('foundations.png', {
      mask: [page.locator('.pu-live-dot')],
    });
  });

  test('foundations — dark', async ({ page }) => {
    await withThemePreference(page, 'dark');
    await page.goto('/dev/foundations');
    await expect(
      page.getByRole('heading', { name: /lockup Accueil/ }),
    ).toBeVisible();
    await settleVisualSurface(page);

    await expect(page).toHaveScreenshot('foundations-dark.png', {
      mask: [page.locator('.pu-live-dot')],
    });
  });
});
