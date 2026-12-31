import type { ReactNode } from 'react';

interface MetricCardProps {
  label: string;
  value: ReactNode;
  unit?: string;
  detail?: ReactNode;
  tone?: 'default' | 'accent' | 'warning';
  testId?: string;
}

export function MetricCard({ label, value, unit, detail, tone = 'default', testId }: MetricCardProps) {
  return (
    <div className={`metric-card metric-card--${tone}`} data-testid={testId}>
      <div className="metric-card__label">{label}</div>
      <div className="metric-card__value-row">
        <span className="metric-card__value">{value}</span>
        {unit ? <span className="metric-card__unit">{unit}</span> : null}
      </div>
      {detail ? <div className="metric-card__detail">{detail}</div> : null}
    </div>
  );
}
