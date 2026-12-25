/** Adds the Host API root to a path such as `/competitions`. */
export function apiUrl(path: `/${string}`): string {
  return `/api${path}`;
}
