/**
 * Culture-invariant natural order (letter/digit segments), aligned with
 * {@link MyClub.PlayUp.Domain.Stages.BracketPairKeyComparer} on the backend.
 */

function isAsciiDigit(char: string): boolean {
  return char >= '0' && char <= '9';
}

function trimLeadingZeros(digits: string): string {
  let start = 0;
  while (start < digits.length - 1 && digits[start] === '0') {
    start++;
  }
  return digits.slice(start);
}

function compareDigitRuns(left: string, right: string): number {
  const trimmedLeft = trimLeadingZeros(left);
  const trimmedRight = trimLeadingZeros(right);

  if (trimmedLeft.length !== trimmedRight.length) {
    return trimmedLeft.length - trimmedRight.length;
  }

  const numericCompare = trimmedLeft.localeCompare(trimmedRight, undefined, {
    sensitivity: 'variant',
  });
  if (numericCompare !== 0) {
    return numericCompare;
  }

  return left.localeCompare(right, undefined, { sensitivity: 'variant' });
}

function compareNaturalSegments(x: string, y: string): number {
  if (x === y) {
    return 0;
  }

  let indexX = 0;
  let indexY = 0;
  while (indexX < x.length && indexY < y.length) {
    const charX = x[indexX]!;
    const charY = y[indexY]!;

    if (isAsciiDigit(charX) && isAsciiDigit(charY)) {
      const startX = indexX;
      while (indexX < x.length && isAsciiDigit(x[indexX]!)) {
        indexX++;
      }
      const startY = indexY;
      while (indexY < y.length && isAsciiDigit(y[indexY]!)) {
        indexY++;
      }

      const digitCompare = compareDigitRuns(
        x.slice(startX, indexX),
        y.slice(startY, indexY),
      );
      if (digitCompare !== 0) {
        return digitCompare;
      }
      continue;
    }

    if (charX !== charY) {
      return charX < charY ? -1 : 1;
    }

    indexX++;
    indexY++;
  }

  return x.length - y.length;
}

/** Natural order for structural keys (slot keys, pair keys, …). */
export function compareNaturalStrings(a: string, b: string): number {
  return compareNaturalSegments(a, b);
}

/** Natural order for bracket pair keys (`P1`, `P10`, `T2-P1`, …). */
export function compareBracketPairKeys(a: string, b: string): number {
  return compareNaturalStrings(a, b);
}
