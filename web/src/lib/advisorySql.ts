import type { Rewrite } from '../api/types';

function columnLabel(rewrite: Rewrite): string {
  return rewrite.column_name ?? `column ${rewrite.column_id}`;
}

export function buildOriginalPredicatePattern(rewrite: Rewrite): string {
  return `YEAR(${columnLabel(rewrite)}) = @year`;
}

export function buildSuggestedPredicatePattern(rewrite: Rewrite): string {
  return rewrite.predicate_text;
}

export function buildAdvisorySqlSnippet(rewrite: Rewrite): string {
  const column = columnLabel(rewrite);
  return [
    '-- Advisory predicate pattern only. The advisor never executes SQL.',
    `-- Validate the requested year in ${rewrite.minimum_year}..${rewrite.maximum_year}.`,
    `-- ${rewrite.application_binding}`,
    `-- Parameter type: ${rewrite.parameter_sql_type}`,
    `-- Replace ${column} with the indexed timestamp column in the reviewed statement.`,
    `WHERE ${rewrite.predicate_text}`,
  ].join('\n');
}
