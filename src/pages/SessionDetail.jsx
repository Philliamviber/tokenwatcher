import { useMemo } from 'react';
import { useParams, Link } from 'react-router-dom';
import KpiCard from '../components/KpiCard.jsx';
import Badge from '../components/Badge.jsx';
import ChartCanvas from '../components/ChartCanvas.jsx';
import { getJob, fmtUsd, fmtTok } from '../lib/data.js';

export default function SessionDetail() {
  const { id } = useParams();
  const job = getJob(id);

  const contextGrowthConfig = useMemo(() => {
    if (!job) return null;
    return {
      type: 'line',
      data: {
        labels: job.timeline.map((c) => c.index),
        datasets: [
          {
            label: 'Input tokens (this call)',
            data: job.timeline.map((c) => c.inputTokens),
            borderColor: '#378ADD',
            backgroundColor: 'rgba(55,138,221,0.15)',
            fill: true,
            tension: 0.2,
            pointRadius: 2,
            yAxisID: 'y'
          },
          {
            label: 'Cumulative context',
            data: job.timeline.map((c) => c.cumulativeContext),
            borderColor: '#D85A30',
            borderDash: [4, 3],
            tension: 0.2,
            pointRadius: 0,
            yAxisID: 'y'
          }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { position: 'bottom' } },
        scales: {
          x: { title: { display: true, text: 'Tool call #' } },
          y: { ticks: { callback: (v) => v.toLocaleString() }, title: { display: true, text: 'Tokens' } }
        }
      }
    };
  }, [job]);

  const toolBreakdownConfig = useMemo(() => {
    if (!job) return null;
    const counts = {};
    job.timeline.forEach((c) => { counts[c.tool] = (counts[c.tool] || 0) + 1; });
    const labels = Object.keys(counts).sort((a, b) => counts[b] - counts[a]);
    return {
      type: 'bar',
      data: {
        labels,
        datasets: [{ label: 'Calls', data: labels.map((l) => counts[l]), backgroundColor: '#5B5EF4' }]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { display: false } },
        scales: { y: { ticks: { stepSize: 1 } } }
      }
    };
  }, [job]);

  const outputVsInputConfig = useMemo(() => {
    if (!job) return null;
    return {
      type: 'bar',
      data: {
        labels: job.timeline.map((c) => c.index),
        datasets: [
          { label: 'Input', data: job.timeline.map((c) => c.inputTokens), backgroundColor: '#378ADD' },
          { label: 'Output', data: job.timeline.map((c) => c.outputTokens), backgroundColor: '#BA7517' }
        ]
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { position: 'bottom' } },
        scales: { x: { stacked: true }, y: { stacked: true, ticks: { callback: (v) => v.toLocaleString() } } }
      }
    };
  }, [job]);

  if (!job) {
    return (
      <div>
        <p className="back-link"><Link to="/sessions">&larr; Back to sessions</Link></p>
        <div className="card">Job not found.</div>
      </div>
    );
  }

  return (
    <div>
      <p className="back-link"><Link to="/sessions">&larr; Back to sessions</Link></p>
      <div className="page-header">
        <h1>{job.name}</h1>
        <p>
          <Badge category={job.category} /> &nbsp; {job.date ? 'Ran ' + job.date : 'Not yet run'}
        </p>
      </div>

      {job.noTranscript && (
        <div className="no-data-note">
          No transcript or task-queue evidence exists for this job. All figures below are AI-estimated from the job
          name/description and typical tool-call patterns for similar work — not measured.
        </div>
      )}

      <div className="kpi-grid">
        <KpiCard label="Est. cost" value={fmtUsd(job.estCost)} />
        <KpiCard label="Total tokens" value={fmtTok(job.totalTokens)} />
        <KpiCard label="Tool calls" value={job.toolCallCount} />
        <KpiCard label="Avg tokens/call" value={fmtTok(Math.round(job.avgTokensPerCall))} />
      </div>

      <div className="card">
        <p className="card-title">Context growth across the session</p>
        <p className="basis-text" style={{ marginBottom: 12 }}>{job.basis}</p>
        <ChartCanvas config={contextGrowthConfig} height={300} ariaLabel="Line chart of input tokens and cumulative context per tool call" />
      </div>

      <div className="card-grid-2">
        <div className="card">
          <p className="card-title">Tool call breakdown</p>
          <ChartCanvas config={toolBreakdownConfig} height={260} ariaLabel="Bar chart of tool call counts by tool name" />
        </div>
        <div className="card">
          <p className="card-title">Input vs output per call</p>
          <ChartCanvas config={outputVsInputConfig} height={260} ariaLabel="Stacked bar chart of input and output tokens per call" />
        </div>
      </div>

      {job.aiSummary && (
        <div className="card">
          <p className="card-title">AI-inferred summary</p>
          <p className="basis-text">{job.aiSummary}</p>
        </div>
      )}

      <div className="card">
        <p className="card-title">Per-call detail</p>
        <table className="data-table">
          <thead>
            <tr>
              <th>#</th>
              <th>Tool</th>
              <th>Input tok</th>
              <th>Output tok</th>
              <th>Cumulative context</th>
            </tr>
          </thead>
          <tbody>
            {job.timeline.map((c) => (
              <tr key={c.index}>
                <td>{c.index}</td>
                <td>{c.tool}</td>
                <td>{fmtTok(c.inputTokens)}</td>
                <td>{fmtTok(c.outputTokens)}</td>
                <td>{fmtTok(c.cumulativeContext)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
