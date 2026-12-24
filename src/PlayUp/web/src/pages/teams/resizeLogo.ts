import { ApiError } from '../../api/http';

/** Longest side of an uploaded logo, in pixels. */
export const MAX_LOGO_SIDE = 256;

const JPEG_QUALITY = 0.9;
const SOURCE_TYPES = new Set(['image/png', 'image/jpeg', 'image/webp']);

/** The browser cannot decode or re-encode the chosen file. */
export class UnreadableImageError extends Error {
  constructor(cause?: unknown) {
    super('The image cannot be read', { cause });
    this.name = 'UnreadableImageError';
  }
}

/**
 * Re-encodes a logo at MAX_LOGO_SIDE at most, keeping its ratio and never
 * enlarging it. Small images are re-encoded too: only the pixels are sent, not
 * the file metadata. JPEG stays JPEG; PNG and WebP become PNG, which keeps
 * transparency.
 */
export async function resizeLogo(file: File): Promise<File> {
  // Re-encoding must not turn a type that Media refuses into an accepted one.
  if (!SOURCE_TYPES.has(file.type)) {
    throw new ApiError(
      400,
      'Media content type not allowed',
      undefined,
      'Media.InvalidContentType',
    );
  }

  let bitmap: ImageBitmap;
  try {
    bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
  } catch (error) {
    throw new UnreadableImageError(error);
  }

  try {
    const scale = Math.min(
      1,
      MAX_LOGO_SIDE / Math.max(bitmap.width, bitmap.height),
    );
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(bitmap.width * scale));
    canvas.height = Math.max(1, Math.round(bitmap.height * scale));

    const context = canvas.getContext('2d');
    if (!context) {
      throw new UnreadableImageError();
    }
    context.imageSmoothingQuality = 'high';
    context.drawImage(bitmap, 0, 0, canvas.width, canvas.height);

    const type = file.type === 'image/jpeg' ? 'image/jpeg' : 'image/png';
    const blob = await new Promise<Blob | null>((resolve) =>
      canvas.toBlob(resolve, type, JPEG_QUALITY),
    );
    if (!blob) {
      throw new UnreadableImageError();
    }

    const name =
      file.type === 'image/webp'
        ? file.name.replace(/\.webp$/i, '.png')
        : file.name;
    return new File([blob], name, { type });
  } finally {
    bitmap.close();
  }
}
