type RatioMessageGaugeTrackMessageKind =
  | 'info'
  | 'success'
  | 'attention'
  | 'danger';

export function ratioMessageGaugeMeterTone(
  kind: RatioMessageGaugeTrackMessageKind,
  overCapacity: boolean,
): 'brand' | 'success' | 'attention' | 'error' | 'neutral' {
  if (overCapacity) {
    return kind === 'danger' ? 'error' : 'attention';
  }
  switch (kind) {
    case 'success':
      return 'success';
    case 'attention':
      return 'attention';
    case 'danger':
      return 'error';
    default:
      return 'brand';
  }
}

export function ratioMessageGaugeFillRatio(
  current: number,
  capacity: number,
): number {
  if (capacity <= 0) {
    return current > 0 ? 1 : 0;
  }
  return Math.min(1, Math.max(0, current / capacity));
}