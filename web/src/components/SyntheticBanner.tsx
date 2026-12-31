import { InfoIcon } from './Icons';
import { StatusBadge } from './StatusBadge';

export function SyntheticBanner() {
  return (
    <div className="synthetic-banner" role="note" aria-label="Synthetic demonstration data">
      <div className="synthetic-banner__icon">
        <InfoIcon />
      </div>
      <div className="synthetic-banner__content">
        <div className="synthetic-banner__title">
          <StatusBadge tone="synthetic">Synthetic demonstration data</StatusBadge>
          <span>Not live SQL Server telemetry</span>
        </div>
        <p>
          Fixture-only demo. No database connection, no SQL execution and no measured performance
          savings. Exposure scores rank observed workload; they are not predicted improvements.
        </p>
      </div>
    </div>
  );
}
