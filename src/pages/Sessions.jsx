import { useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Badge from '../components/Badge.jsx';
import { getJobs, fmtUsd, fmtTok } from '../lib/data.js';

const SORTERS = {
  cost: (a, b) => b.estCost - a.estCost,
  tokens: (a, b) => b.totalTokens - a.totalTokens,
  calls: (a, b) => b.toolCallCount - a.toolCallCount,
  name: (a, b) => a.name.localeCompare(b.name)
};

export default function Sessions() {
  const jobs = getJobs();
  const [sortKey, setSortKey] = useState('cost');
  const navigate = useNavigate();

  const sorted = useMemo(() => [...jobs].sort(SORTERS[sortKey]), [jobs, sortKey]);

  return (
    <div>
      <div className="page-header">
        <h1>Sessions & Jobs</h1>
        <p>All {jobs.length} jobs tracked, sorted by {sortKey}. Click a row to drill in.</p>
      </div>

      <div className="card">
        <div style={{ display: 'flex', gap: 8, marginBottom: 16, flexWrap: 'wrap' }}>
          {Object.keys(SORTERS).map((k) => (
            <button
              key={k}
              onClick={() => setSortKey(k)}
              className="badge"
              style={{
                cursor: 'pointer',
                border: '1px solid var(--border)',
                background: sortKey === k ? 'var(--accent)' : 'var(--bg-card)',
                color: sortKey === k ? '#fff' : 'var(--text-secondary)'
              }}
            >
              Sort: {k}
            </button>
          ))}
        </div>

        <table className="data-table">
          <thead>
            <tr>
              <th>Job</th>
              <th>Category</th>
              <th>Date</th>
              <th>Tool calls</th>
              <th>Input tok</th>
              <th>Output tok</th>
              <th>Total tok</th>
              <th>Est. cost</th>
            </tr>
          </thead>
          <tbody>
            {sorted.map((j) => (
              <tr key={j.id} className="row-link" onClick={() => navigate('/sessions/' + j.id)}>
                <td>
                  <Link to={'/sessions/' + j.id} onClick={(e) => e.stopPropagation()}>{j.name}</Link>
                </td>
                <td><Badge category={j.category} /></td>
                <td>{j.date || '—'}</td>
                <td>{j.toolCallCount}</td>
                <td>{fmtTok(j.inputTokens)}</td>
                <td>{fmtTok(j.outputTokens)}</td>
                <td>{fmtTok(j.totalTokens)}</td>
                <td>{fmtUsd(j.estCost)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
