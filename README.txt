Token Report Generator — setup & publish

WHAT THIS IS
A Vite + React + Chart.js "SaaS" dashboard for visualizing and drilling into
token/cost estimates across your VS Code Claude Code jobs and Cowork sessions.
Pages: Overview (KPIs + multiple charts), Sessions (sortable table), Session
Detail (per-job drill-down with context-growth chart and per-call breakdown),
Methodology (explains how every number was estimated).

All dollar figures are estimates priced at Claude API rates as a yardstick —
Claude Pro itself is a flat $20/month subscription, not pay-per-token. See
the in-app Methodology page for full detail, including why two jobs are
flagged "named, never run" and three are flagged "AI-inferred guess" with
zero real evidence behind them.

1) RUN IT LOCALLY (dev mode)
   Unzip this folder anywhere, then in a terminal:
       cd token-report-generator
       npm install
       npm run dev
   Open the URL it prints (usually http://localhost:5173).

   To regenerate the underlying data (src/data/sessions.json) from the
   simulation model:
       npm run generate-data

2) BUILD FOR PRODUCTION
       npm run build
   Output goes to dist/. Preview it with: npm run preview

3) PUBLISH AS A NEW PRIVATE GITHUB REPO
   Easiest: double-click push-to-github.bat in the parent folder (next to
   this one). It will, in order:
     - check that node, npm, git, and gh are on your PATH
     - run npm install and npm run build inside this folder
     - git init / add / commit
     - check gh auth status
     - create a private GitHub repo named "token-report-generator" and push
   Everything it does is logged to push-log.txt next to the script — open
   that file afterward to confirm each step succeeded (especially the
   "gh auth status" and "gh repo create" sections). If gh isn't installed
   or isn't logged in, that step will fail and the log will say so — run
   `gh auth login` first, then re-run the script.

   Prefer doing it by hand? From this folder:
       git init
       git add -A
       git commit -m "Initial commit: token report generator dashboard"
       gh repo create token-report-generator --private --source=. --remote=origin --push

REQUIREMENTS
   Node.js 18+, git, and the GitHub CLI (gh, authenticated via `gh auth login`).
