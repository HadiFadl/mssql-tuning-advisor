import { describe, expect, it } from 'vitest';
import {
  UNAVAILABLE,
  actionLabel,
  executionTypeLabel,
  formatDurationMs,
  formatExactMs,
  formatExposure,
  formatInteger,
  formatLogicalReads,
  formatReadPagesExact,
  formatUtcTimestamp,
  formatWaits,
  gradeLabel,
  inputFormatLabel,
} from './format';

describe('format helpers', () => {
  it('formats Q42 metrics with readable units', () => {
    expect(formatInteger(1200)).toBe('1,200');
    expect(formatDurationMs(36000)).toBe('36 s');
    expect(formatDurationMs(240000)).toBe('240 s');
    expect(formatDurationMs(200)).toBe('200 ms');
    expect(formatExactMs(36000)).toBe('36,000 ms');
    expect(formatLogicalReads(1800000)).toBe('1.8 million');
    expect(formatReadPagesExact(1800000)).toBe('1,800,000 pages');
    expect(formatExposure(18.5)).toBe('18.5');
  });

  it('shows missing values as unavailable instead of zero', () => {
    expect(formatExposure(null)).toBe(UNAVAILABLE);
    expect(formatInteger(null)).toBe(UNAVAILABLE);
    expect(formatDurationMs(undefined)).toBe(UNAVAILABLE);
    expect(formatLogicalReads(null)).toBe(UNAVAILABLE);
    expect(formatWaits(null, false)).toBe(UNAVAILABLE);
    expect(formatWaits({ Lock: 150 }, false)).toBe(UNAVAILABLE);
  });

  it('formats wait categories and timestamps', () => {
    expect(formatWaits({ Lock: 150, 'Buffer IO': 3600 }, true)).toBe(
      'Buffer IO: 3,600 ms · Lock: 150 ms',
    );
    expect(formatWaits(null, true)).toBe(UNAVAILABLE);
    expect(formatUtcTimestamp('2026-01-05T08:00:00Z')).toContain('2026');
    expect(formatUtcTimestamp('2026-01-05T08:00:00Z')).toContain('08:00');
    expect(formatUtcTimestamp('2026-01-05T08:00:00Z')).toContain('UTC');
  });

  it('labels execution categories and fixture sources', () => {
    expect(executionTypeLabel(0)).toBe('Regular');
    expect(executionTypeLabel(3)).toBe('Aborted');
    expect(executionTypeLabel(4)).toBe('Exception');
    expect(executionTypeLabel(9)).toBe('Type 9');
    expect(inputFormatLabel('raw_microseconds')).toContain('raw microsecond');
    expect(inputFormatLabel('aggregated_milliseconds')).toContain('aggregated millisecond');
    expect(gradeLabel('corroborated')).toBe('Corroborated');
    expect(actionLabel('test_rewrite_suppress_covered_index')).toBe(
      'Test rewrite; suppress covered index',
    );
  });
});
