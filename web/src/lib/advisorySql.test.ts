import { describe, expect, it } from 'vitest';
import { makeRecommendation } from '../test/fixtures';
import {
  buildAdvisorySqlSnippet,
  buildOriginalPredicatePattern,
  buildSuggestedPredicatePattern,
} from './advisorySql';

describe('advisory SQL formatting', () => {
  it('renders original and suggested predicate patterns from API rewrite fields', () => {
    const rewrite = makeRecommendation().rewrite!;
    expect(buildOriginalPredicatePattern(rewrite)).toBe('YEAR(column 3) = @year');
    expect(buildSuggestedPredicatePattern(rewrite)).toBe(
      'column 3 >= @startUtc AND column 3 < @endUtc',
    );
  });

  it('renders a non-executable advisory snippet with parameter guidance', () => {
    const snippet = buildAdvisorySqlSnippet(makeRecommendation().rewrite!);
    expect(snippet).toContain('The advisor never executes SQL.');
    expect(snippet).toContain('Validate the requested year in 1..9998.');
    expect(snippet).toContain('Parameter type: datetime2(0)');
    expect(snippet).toContain('WHERE column 3 >= @startUtc AND column 3 < @endUtc');
    expect(snippet).not.toMatch(/\b(DROP|DELETE|INSERT|UPDATE|EXEC)\b/i);
  });
});
