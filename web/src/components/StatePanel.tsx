import type { ReactNode } from 'react';
import { AlertIcon, RefreshIcon } from './Icons';

interface StatePanelProps {
  tone?: 'info' | 'warning' | 'danger' | 'empty';
  title: string;
  children?: ReactNode;
  actionLabel?: string;
  onAction?: () => void;
  testId?: string;
}

export function StatePanel({
  tone = 'info',
  title,
  children,
  actionLabel,
  onAction,
  testId,
}: StatePanelProps) {
  return (
    <section className={`state-panel state-panel--${tone}`} role={tone === 'danger' ? 'alert' : undefined} data-testid={testId}>
      <div className="state-panel__icon">
        <AlertIcon />
      </div>
      <div className="state-panel__body">
        <h2>{title}</h2>
        {children ? <div className="state-panel__content">{children}</div> : null}
        {actionLabel && onAction ? (
          <button type="button" className="button button--primary" onClick={onAction}>
            <RefreshIcon width={16} height={16} />
            {actionLabel}
          </button>
        ) : null}
      </div>
    </section>
  );
}

export function LoadingPanel({ label = 'Loading synthetic workload…' }: { label?: string }) {
  return (
    <div className="loading-panel" role="status" aria-live="polite">
      <div className="loading-spinner" aria-hidden="true" />
      <span>{label}</span>
    </div>
  );
}

export function InlineError({ title, message }: { title: string; message: string }) {
  return (
    <div className="inline-error" role="alert">
      <strong>{title}</strong>
      <span>{message}</span>
    </div>
  );
}
