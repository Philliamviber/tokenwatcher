import { getTotals } from '../lib/data.js';

export default function Methodology() {
  const totals = getTotals();

  return (
    <div>
      <div className="page-header">
        <h1>Methodology</h1>
        <p>How these numbers were produced, and what they're not.</p>
      </div>

      <div className="card methodology-body">
        <p className="card-title">What this dashboard is</p>
        <p>
          None of these numbers come from real Anthropic billing data — Claude Pro is a flat $20/month subscription
          with no per-token invoice to read from. Every figure here is a <strong>simulated estimate</strong>,
          built so token usage can be reasoned about and compared across jobs, not treated as a real cost ledger.
        </p>

        <p className="card-title">Three evidence tiers</p>
        <p>
          Jobs are labeled by how much real evidence backs their numbers. <strong>Measured</strong> sessions
          have an actual transcript: real tool calls were counted directly from the session's JSONL log.{' '}
          <strong>Named, never-run</strong> jobs (the two VS Code jobs from the scheduled task) have a real name
          and task description, but no transcript exists yet — their tool-call sequence is a plausible reconstruction
          based on what that kind of task typically requires. <strong>AI-inferred guesses</strong> have neither a
          transcript nor a name — they were invented to fill out the requested list of 10, and are flagged everywhere
          in the app with a warning banner and an explicit "no evidence" note.
        </p>

        <p className="card-title">The "context snowball" model</p>
        <p>
          Claude-style agent loops resend the entire conversation (system prompt + full history) as input tokens on
          every single tool call. Output per turn stays small and roughly flat. So a session's cost doesn't scale
          linearly with tool calls — it scales closer to quadratically, because call #40 pays for re-sending
          everything calls #1&ndash;39 produced. The simulation models this directly: each call's input tokens equal a
          fixed system-prompt baseline ({(9500).toLocaleString()} tokens) plus the running history, and after each
          call the history grows by that call's output plus a tool-specific "result size" weight (a screenshot or
          skill load costs far more context than a TaskUpdate). This is also the main lever for actually reducing
          cost: shorter sessions, fewer heavyweight tool results, and summarizing/compacting context mid-session all
          flatten the curve.
        </p>

        <p className="card-title">Pricing basis</p>
        <p>
          Dollar figures price the simulated token counts at Claude Sonnet 4.6 API rates ($3 / MTok input,
          $15 / MTok output) purely as a common yardstick — "what would this have cost on pay-per-token pricing."
          Claude Pro itself is flat-rate, so the "% of Pro plan" KPI just shows that yardstick cost as a fraction of
          the $20/month subscription price, not an actual overage or charge.
        </p>

        <p className="card-title">Why this differs from the quick chat estimate</p>
        <p>
          An earlier, faster pass in chat ballparked roughly 265,500 tokens and $1.68 total across these jobs, using
          flat per-session token guesses. This dashboard's totals are higher
          (~{totals.totalTokens.toLocaleString()} tokens, ~${totals.estCost.toFixed(2)}) because it properly
          simulates per-call context resending instead of a flat estimate per session — longer sessions get
          disproportionately more expensive once every call's full-history resend is accounted for. Treat the
          dashboard figures as the more methodologically honest estimate, and the chat figures as a rough first pass.
        </p>

        <p className="card-title">Limitations</p>
        <p>
          This is a model, not a measurement. Real tool-result sizes vary a lot by content (a 200-line file Read
          costs more than a 10-line one); the simulation uses fixed per-tool averages. Named-unrun and guess jobs
          are inherently speculative. Treat every number here as directional — useful for comparing jobs and
          spotting which sessions are context-heavy, not as a literal invoice.
        </p>
      </div>
    </div>
  );
}
