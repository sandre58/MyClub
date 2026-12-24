import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { resizeLogo, UnreadableImageError } from './resizeLogo';

const close = vi.fn();
const drawImage = vi.fn();

function decodesTo(width: number, height: number) {
  vi.stubGlobal(
    'createImageBitmap',
    vi.fn().mockResolvedValue({ width, height, close }),
  );
}

function logo(type: string, name = 'logo') {
  return new File(['original'], name, { type });
}

describe('resizeLogo', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({
      drawImage,
    } as unknown as CanvasRenderingContext2D);
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(
      (callback, type) => callback(new Blob(['encoded'], { type })),
    );
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it.each([
    [1024, 512, 256, 128],
    [300, 900, 85, 256],
    [40, 20, 40, 20],
    [5000, 2, 256, 1],
  ])('draws a %ix%i image at %ix%i', async (w, h, width, height) => {
    decodesTo(w, h);

    await resizeLogo(logo('image/png'));

    expect(drawImage).toHaveBeenCalledWith(
      expect.anything(),
      0,
      0,
      width,
      height,
    );
    expect(close).toHaveBeenCalledTimes(1);
  });

  it.each([
    ['image/jpeg', 'a.jpg', 'image/jpeg', 'a.jpg'],
    ['image/png', 'a.png', 'image/png', 'a.png'],
    ['image/webp', 'a.webp', 'image/png', 'a.png'],
  ])('re-encodes %s', async (type, name, encodedType, encodedName) => {
    decodesTo(10, 10);

    const result = await resizeLogo(logo(type, name));

    expect(result.type).toBe(encodedType);
    expect(result.name).toBe(encodedName);
    expect(result.size).toBe('encoded'.length);
  });

  it('applies the photo orientation while decoding', async () => {
    decodesTo(10, 10);
    const file = logo('image/jpeg');

    await resizeLogo(file);

    expect(createImageBitmap).toHaveBeenCalledWith(file, {
      imageOrientation: 'from-image',
    });
  });

  it('refuses a type that Media does not accept', async () => {
    decodesTo(10, 10);

    await expect(resizeLogo(logo('image/gif'))).rejects.toMatchObject({
      code: 'Media.InvalidContentType',
    });
    expect(createImageBitmap).not.toHaveBeenCalled();
  });

  it('reports a file the browser cannot decode', async () => {
    vi.stubGlobal(
      'createImageBitmap',
      vi.fn().mockRejectedValue(new Error('decode')),
    );

    await expect(resizeLogo(logo('image/png'))).rejects.toBeInstanceOf(
      UnreadableImageError,
    );
  });
});
