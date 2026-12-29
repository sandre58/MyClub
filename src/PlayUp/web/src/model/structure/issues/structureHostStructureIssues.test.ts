import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';
import { structureDiagnosticMeta } from './structureDiagnosticPresentation';

/**
 * C# files declaring the issue codes emitted on StructureView stages. Codes are
 * read from the source so that a new Host code cannot be missed here.
 */
const HOST_ISSUE_CODE_SOURCES = [
  'Stages/Flow/CompetitionFlowAnalyzer.cs',
  'Stages/Flow/StructurePathDestinationIssues.cs',
];

const CODE_CONSTANT = /\bconst string \w+ =\s*"([^"]+)";/g;

function readHostIssueCodes(source: string): string[] {
  const path = join(
    dirname(fileURLToPath(import.meta.url)),
    '../../../../../MyClub.PlayUp.Application',
    source,
  );
  return Array.from(
    readFileSync(path, 'utf8').matchAll(CODE_CONSTANT),
    (match) => match[1],
  );
}

describe('Host structureIssues ↔ SPA presentation', () => {
  it.each(HOST_ISSUE_CODE_SOURCES)(
    'maps every issue code of %s to structureDiagnosticMeta',
    (source) => {
      const codes = readHostIssueCodes(source);
      expect(codes.length).toBeGreaterThan(0);
      for (const code of codes) {
        expect(structureDiagnosticMeta(code), code).not.toBeNull();
      }
    },
  );
});
