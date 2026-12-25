import { afterEach, describe, expect, it, vi } from 'vitest';
import { mediaContentUrl } from '../playup-ui/mediaContentUrl';
import { apiUrl } from './apiUrl';
import { getJson } from './http';
import { uploadMedia } from './media';

describe('API root', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('prefixes a path with /api', () => {
    expect(apiUrl('/competitions')).toBe('/api/competitions');
  });

  it('applies to media content addresses', () => {
    expect(mediaContentUrl('abc')).toBe('/api/media/abc/content');
  });

  it('applies to JSON reads and uploads', async () => {
    const fetchMock = vi.fn(async () => new Response('{"id":"abc"}'));
    vi.stubGlobal('fetch', fetchMock);

    await getJson('/competitions');
    await uploadMedia(new File(['x'], 'logo.png'));

    expect(fetchMock).toHaveBeenNthCalledWith(1, '/api/competitions');
    expect(fetchMock).toHaveBeenNthCalledWith(
      2,
      '/api/media',
      expect.objectContaining({ method: 'POST' }),
    );
  });
});
