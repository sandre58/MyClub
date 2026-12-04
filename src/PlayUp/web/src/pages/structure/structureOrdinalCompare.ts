/**
 * UTF-16 code-unit order, aligned with .NET {@code StringComparer.Ordinal}
 * (e.g. {@link ProgressionPathExpander} bracket-pair expand).
 */
export function compareOrdinal(a: string, b: string): number {
  if (a < b) {
    return -1;
  }
  if (a > b) {
    return 1;
  }
  return 0;
}
