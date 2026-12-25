/**
 * Media upload (multipart).
 */
import { apiUrl } from './apiUrl';
import { throwIfNotOk } from './http';

/** POST /api/media — multipart file upload → Media metadata. */
export async function uploadMedia(
  file: File,
  signal?: AbortSignal,
): Promise<{ id: string }> {
  const form = new FormData();
  form.append('file', file);
  const response = await fetch(apiUrl('/media'), {
    method: 'POST',
    body: form,
    signal,
  });
  await throwIfNotOk(response);
  return (await response.json()) as { id: string };
}
