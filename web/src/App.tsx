import { DatabaseIcon, ShieldIcon } from './components/Icons';
import { StatePanel } from './components/StatePanel';
import { SyntheticBanner } from './components/SyntheticBanner';
import { StatusBadge } from './components/StatusBadge';
import { DashboardPage } from './pages/DashboardPage';
import { QueryDetailPage } from './pages/QueryDetailPage';
import { Link, useRoute } from './router';

function NotFoundPage() {
  return (
    <div className="page">
      <StatePanel tone="warning" title="Page not found" testId="route-not-found-state">
        <p>The requested dashboard route does not exist.</p>
        <p>
          <Link to="/" className="button button--primary">
            Back to workload dashboard
          </Link>
        </p>
      </StatePanel>
    </div>
  );
}

export default function App() {
  const route = useRoute();

  return (
    <div className="app-shell">
      <a className="skip-link" href="#main-content">
        Skip to main content
      </a>
      <header className="app-header">
        <div className="app-header__inner">
          <Link to="/" className="brand" aria-label="SQL Server Tuning Advisor dashboard">
            <span className="brand__mark" aria-hidden="true">
              <DatabaseIcon width={22} height={22} />
            </span>
            <span>
              <span className="brand__name">SQL Server Tuning Advisor</span>
              <span className="brand__subtitle">Read-only performance review</span>
            </span>
          </Link>
          <nav className="app-nav" aria-label="Primary navigation">
            <Link to="/" className="app-nav__link">
              Workload dashboard
            </Link>
            <span className="app-nav__boundary" title="No SQL execution capability">
              <ShieldIcon width={16} height={16} />
              <StatusBadge tone="synthetic">Advisory only</StatusBadge>
            </span>
          </nav>
        </div>
      </header>
      <SyntheticBanner />
      <main id="main-content" tabIndex={-1} className="app-main">
        {route.name === 'dashboard' ? <DashboardPage /> : null}
        {route.name === 'query' ? <QueryDetailPage queryId={route.queryId} /> : null}
        {route.name === 'notFound' ? <NotFoundPage /> : null}
      </main>
      <footer className="app-footer">
        <div className="app-footer__inner">
          <span>Synthetic fixture demo · no live SQL Server, PostgreSQL or AI provider connection.</span>
          <span>Read-only review · no tuning DDL or SQL execution endpoints.</span>
        </div>
      </footer>
    </div>
  );
}
