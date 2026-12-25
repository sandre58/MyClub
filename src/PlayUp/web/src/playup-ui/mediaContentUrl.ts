import { apiUrl } from '../api/apiUrl';

/** Relative URL for Media binary content. */
export function mediaContentUrl(mediaId: string): string {
  return apiUrl(`/media/${mediaId}/content`);
}
