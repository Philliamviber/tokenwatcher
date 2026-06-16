import { useMemo } from 'react';
import { Link } from 'react-router-dom';
import KpiCard from '../components/KpiCard.jsx';
import ChartCanvas from '../components/ChartCanvas.jsx';
import Legend from '../components/Legend.jsx';
import { getJobs, getTotals, CATEGORY_META, fmtUsd, fmtTok } from '../lib/data.js';

export default function Overview() {
  const jobs = getJobs();
  const totals = getTotals();

  const sorted = useMemo(() => [...jobs].sort((a, b) => b.estCost - a.estCost), [jobs]);

  const costByJobConfig = {
    type: 'bar',
    data: {
      labels: sorted.map((j) => j.name),
      datasets: [{
        label: 'Estimated cost ($)',
        data: sorted.map((j) => j.estCost),
        backgroundColor: sorted.map((j) => CATEGORY_META[j.category].color)
      }]
    },
    options: {
      indexAxis: 'y',
      responsive: true,
      maintainAspectRatio: false,
      plugins: { legend: { display: false }, tooltip: { callbacks: { label: (ctx) => '$' + ctx.parsed.x.toFixed(3) } } },
      scales: { x: { ticks: { callback: (v) => '$' + v.toFixed(2) } } }
    }
  };

  const tokenStackConfig = {
    type: 'bar',
    data: {
      labels: sorted.map((j) => j.name),
      datasets: [
        { label: 'Input tokens', data: sorted.map((j) => j.inputTokens), backgroundColor: '#378ADD' },
        { label: 'Output tokens', data: sorted.map((j) => j.outputTokens), backgroundColor: '#BA7517' }
      ]
    },
    options: {
      indexAxis: 'y',
      responsive: true,
      maintainAspectRatio: false,
      plugins: { legend: { display: false }, tooltip: { callbacks: { label: (ctx) => ctx.dataset.label + ': ' + ctx.parsed.x.toLocaleString() } } },
      scales: { x: { stacked: true, ticks: { callback: (v) => v.toLocaleString() } }, y: { stacked: true } }
    }
  };

  const byCategory = useMemo(() => {
    const acc = {};
    jobs.forEach((j) => {
      acc[j.category] = acc[j.category] || { cost: 0, tokens: 0, count: 0 };
      acc[j.category].cost += j.estCost;
      acc[j.category].tokens += j.totalTokens;
      acc[j.category].count += 1;
    });
    return acc;
  }, [jobs]);

  const categoryDonutConfig = {
    type: 'doughnut',
    data: {
      labels: Object.keys(byCategory).map((c) => CATEGORY_META[c].label),
      datasets: [{
        data: Object.values(byCategory).map((v) => Math.round(v.cost * 1000) / 1000),
        backgroundColor: Object.keys(byCategory).map((c) => CATEGORY_META[c].color)
      }]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      plugins: {
        legend: { display: false },
        tooltip: { callbacks: { label: (ctx) => ctx.label + ': $' + ctx.parsed.toFixed(3) } }
      }
    }
  };

  const efficiencyConfig = {
    type: 'scatter',
    data: {
      datasets: [{
        label: 'Jobs',
        data: jobs.map((j) => ({ x: j.toolCallCount, y: j.avgTokensPerCall, r: 6 })),
        backgroundColor: jobs.map((j) => CATEGORY_META[j.category].color)
      }]
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      plugins: {
        legend: { display: false },
        tooltip: {
          callbacks: {
            label: (ctx) => {
              const job = jobs[ctx.dataIndex];
              return job.name + ': ' + job.toolCallCount + ' calls, ' + job.avgTokensPerCall.toLocaleString() + ' avg tok/call';
            }
          }
        }
      },
      scales: {
        x: { title: { display: true, text: 'Tool calls in session' } },
        y: { title: { display: true, text: 'Avg tokens per call' } }
      }
    }
  };

  const cumulativeConfig = useMemo(() => {
    const longest = [...jobs].sort((a, b) => b.timeline.length - a.timeline.length).slice(0, 4);
    return {
      type: 'line',
      data: {
        labels: Array.from({ length: Math.max(...longest.map((j) => j.timeline.length)) }, (_, i) => i + 1),
        datasets: longest.map((j) => ({
          label: j.name,
          data: j.timeline.map((c) => c.inputTokens),
          borderColor: CATEGORY_META[j.category].color,
          backgroundColor: CATEGORY_META[j.category].color,
          borderDash: j.category === 'guess' ? [4, 3] : j.category === 'named-unrun' ? [2, 2] : [],
          tension: 0.25,
          pointRadius: 2
        }))
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { display: false } },
        scales: {
          x: { title: { display: true, text: 'Tool call #' } },
          y: { title: { display: true, text: 'Input tokens for that call' }, ticks: { callback: (v) => v.toLocaleString() } }
        }
      }
    };
  }, [jobs]);

  return (
    <div>
      <div className="page-header">
        <h1>Overview</h1>
        <p>Token usage and cost estimates across {jobs.length} jobs and sessions.</p>
      </div>

      <div className="kpi-grid">
        <KpiCard label="Total tokens" value={fmtTok(totals.totalTokens)} />
        <KpiCard label="Input / output" value={fmtTok(totals.inputTokens) + ' / ' + fmtTok(totals.outputTokens)} />
        <KpiCard label="Est. API-equiv cost" value={fmtUsd(totals.estCost)} sub="Sonnet 4.6 rates, not real billing" />
        <KpiCard label="% of Pro plan" value={totals.pctOfProMonthly + '%'} sub="$20/mo flat, for comparison only" />
        <KpiCard label="Jobs tracked" value={jobs.length} />
      </div>

      <div className="card">
        <p className="card-title">Estimated cost per job</p>
        <Legend items={Object.values(CATEGORY_META)} />
        <ChartCanvas config={costByJobConfig} height={Math.max(jobs.length * 38, 280)} ariaLabel="Horizontal bar chart of estimated cost per job" />
      </div>

      <div className="card">
        <p className="card-title">Input vs output tokens per job</p>
        <Legend items={[{ label: 'Input tokens', color: '#378ADD' }, { label: 'Output tokens', color: '#BA7517' }]} />
        <ChartCanvas config={tokenStackConfig} height={Math.max(jobs.length * 38, 280)} ariaLabel="Stacked horizontal bar chart of input and output tokens per job" />
      </div>

      <div className="card-grid-2">
        <div className="card">
          <p className="card-title">Cost share by job category</p>
          <ChartCanvas config={categoryDonutConfig} height={260} ariaLabel="Donut chart of cost share by job category" />
        </div>
        <div className="card">
          <p className="card-title">Efficiency: tool calls vs avg tokens/call</p>
          <ChartCanvas config={efficiencyConfig} height={260} ariaLabel="Scatter plot of tool call count versus average tokens per call" />
        </div>
      </div>

      <div className="card">
        <p className="card-title">Context snowball: input tokens per call (4 longest sessions)</p>
        <p className="basis-text" style={{ marginBottom: 12 }}>
          Each line shows how expensive a single tool call gets as a session goes on — every call resends the whole
          growing conversation, so input tokens climb call over call. This is the clearest lever for optimization:
          shorter sessions, or summarizing context mid-session, flatten this curve.
        </p>
        <ChartCanvas config={cumulativeConfig} height={280} ariaLabel="Line chart of input tokens per tool call across the four longest sessions" />
      </div>

      <p><Link to="/sessions" className="back-link">View all sessions &rarr;</Link></p>
    </div>
  );
}
