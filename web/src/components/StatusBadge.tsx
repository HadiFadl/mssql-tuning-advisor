import type { ReactNode } from 'react';

export type BadgeTone =
  | 'neutral'
  | 'info'
  | 'success'
  | 'warning'
  | 'danger'
  | 'synthetic'
  | 'accent';

interface StatusBadgeProps {
  tone?: BadgeTone;
  children: ReactNode;
  title?: string;
}

export function StatusBadge({ tone = 'neutral', children, title }: StatusBadgeProps) {
  return (
    <span className={`badge badge--${tone}`} title={title}>
      {children}
    </span>
  );
}

export function gradeTone(grade: string): BadgeTone {
  switch (grade) {
    case 'corroborated':
      return 'success';
    case 'lab_verified':
      return 'accent';
    case 'clue':
      return 'warning';
    default:
      return 'neutral';
  }
}

export function evidenceTone(kind: string): BadgeTone {
  switch (kind) {
    case 'observed':
      return 'success';
    case 'inferred':
      return 'info';
    case 'unavailable':
      return 'warning';
    case 'estimated':
      return 'neutral';
    default:
      return 'neutral';
  }
}

export function actionTone(action: string): BadgeTone {
  switch (action) {
    case 'test_rewrite_suppress_covered_index':
      return 'success';
    case 'compare_rewrite_and_index_in_lab':
      return 'info';
    case 'collect_more_evidence':
    case 'manual_review':
      return 'warning';
    case 'investigate_blocking':
      return 'danger';
    default:
      return 'neutral';
  }
}

export function confidenceTone(confidence: string): BadgeTone {
  switch (confidence) {
    case 'high':
      return 'success';
    case 'medium':
      return 'info';
    case 'low':
      return 'warning';
    default:
      return 'neutral';
  }
}
