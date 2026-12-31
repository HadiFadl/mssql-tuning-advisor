import { describe, expect, it } from 'vitest';
import { parseRoute } from './router';

describe('parseRoute', () => {
  it('resolves the dashboard and query detail routes', () => {
    expect(parseRoute('/')).toEqual({ name: 'dashboard' });
    expect(parseRoute('')).toEqual({ name: 'dashboard' });
    expect(parseRoute('/queries/42')).toEqual({ name: 'query', queryId: '42' });
    expect(parseRoute('/queries/42/')).toEqual({ name: 'query', queryId: '42' });
  });

  it('decodes query ids and returns notFound for unknown routes', () => {
    expect(parseRoute('/queries/query%2042')).toEqual({ name: 'query', queryId: 'query 42' });
    expect(parseRoute('/unknown')).toEqual({ name: 'notFound' });
  });

  it('returns notFound for malformed percent-encoding instead of throwing', () => {
    expect(parseRoute('/queries/%E0%A4%A')).toEqual({ name: 'notFound' });
  });
});
