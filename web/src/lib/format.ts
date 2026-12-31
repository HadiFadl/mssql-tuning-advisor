const integerFormatter = new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 });
const decimalFormatter = new Intl.NumberFormat('en-US', { maximumFractionDigits: 2 });
const compactFormatter = new Intl.NumberFormat('en-US', {
  maximumFractionDigits: 2,
});

export const UNAVAILABLE = 'Unavailable';

export function formatInteger(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return UNAVAILABLE;
  }

  return integerFormatter.format(value);
}

export function formatNumber(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return UNAVAILABLE;
  }

  return decimalFormatter.format(value);
}

export function formatExactMs(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return UNAVAILABLE;
  }

  return `${decimalFormatter.format(value)} ms`;
}

export function formatDurationMs(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return UNAVAILABLE;
  }

  if (Math.abs(value) < 1000) {
    return `${decimalFormatter.format(value)} ms`;
  }

  return `${decimalFormatter.format(value / 1000)} s`;
}

export function formatLogicalReads(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return UNAVAILABLE;
  }

  if (Math.abs(value) >= 1_000_000) {
    return `${compactFormatter.format(value / 1_000_000)} million`;
  }

  return integerFormatter.format(value);
}

export function formatReadPagesExact(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return UNAVAILABLE;
  }

  const unit = Math.abs(value) === 1 ? 'page' : 'pages';
  return `${decimalFormatter.format(value)} ${unit}`;
}

export function formatExposure(value: number | null | undefined): string {
  if (value === null || value === undefined || Number.isNaN(value)) {
    return UNAVAILABLE;
  }

  return decimalFormatter.format(value);
}

export function formatUtcTimestamp(iso: string | null | undefined): string {
  if (!iso) {
    return UNAVAILABLE;
  }

  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) {
    return iso;
  }

  const formatted = new Intl.DateTimeFormat('en-US', {
    timeZone: 'UTC',
    year: 'numeric',
    month: 'short',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date);

  return `${formatted} UTC`;
}

export function executionTypeLabel(code: number): string {
  switch (code) {
    case 0:
      return 'Regular';
    case 3:
      return 'Aborted';
    case 4:
      return 'Exception';
    default:
      return `Type ${code}`;
  }
}

export function executionTypeDescription(code: number): string {
  switch (code) {
    case 0:
      return 'Completed regular executions included in ranking';
    case 3:
      return 'Aborted executions kept outside ranking totals';
    case 4:
      return 'Executions that failed with an exception';
    default:
      return `Execution type ${code}`;
  }
}

export function inputFormatLabel(format: string): string {
  switch (format) {
    case 'raw_microseconds':
      return 'Synthetic raw microsecond fixture';
    case 'aggregated_milliseconds':
      return 'Synthetic aggregated millisecond fixture';
    default:
      return `Synthetic fixture (${format})`;
  }
}

export function actionLabel(action: string): string {
  switch (action) {
    case 'test_rewrite_suppress_covered_index':
      return 'Test rewrite; suppress covered index';
    case 'compare_rewrite_and_index_in_lab':
      return 'Compare rewrite and index in lab';
    case 'collect_more_evidence':
      return 'Collect more evidence';
    case 'investigate_blocking':
      return 'Investigate blocking';
    case 'manual_review':
      return 'Manual review required';
    default:
      return action.replaceAll('_', ' ');
  }
}

export function gradeLabel(grade: string): string {
  switch (grade) {
    case 'clue':
      return 'Clue';
    case 'corroborated':
      return 'Corroborated';
    case 'lab_verified':
      return 'Lab verified';
    default:
      return grade;
  }
}

export function confidenceLabel(confidence: string): string {
  switch (confidence) {
    case 'low':
      return 'Low confidence';
    case 'medium':
      return 'Medium confidence';
    case 'high':
      return 'High confidence';
    default:
      return confidence;
  }
}

export function evidenceKindLabel(kind: string): string {
  switch (kind) {
    case 'observed':
      return 'Observed';
    case 'estimated':
      return 'Estimated';
    case 'inferred':
      return 'Inferred';
    case 'unavailable':
      return 'Unavailable';
    default:
      return kind;
  }
}

export function formatWaits(waits: Record<string, number> | null | undefined, available: boolean): string {
  if (!available || waits === null || waits === undefined) {
    return UNAVAILABLE;
  }

  const entries = Object.entries(waits);
  if (entries.length === 0) {
    return 'None captured';
  }

  return entries
    .sort(([left], [right]) => left.localeCompare(right))
    .map(([category, milliseconds]) => `${category}: ${formatExactMs(milliseconds)}`)
    .join(' · ');
}
