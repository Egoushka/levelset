<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/banner-dark.svg">
  <img alt="levelset: Score a site out of 100 for how ready it is for AI agents (WebMCP, MCP, x402, llms.txt), with a fix for every finding." src=".github/readme/banner-light.svg" width="100%">
</picture>

<p>
  <a href="https://github.com/Egoushka/levelset/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/Egoushka/levelset/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE.md"><img alt="Licence: FSL-1.1-ALv2" src="https://img.shields.io/badge/licence-FSL--1.1--ALv2-5f5a51"></a>
</p>

Score a site out of 100 for how ready it is for AI agents (WebMCP, MCP, x402, llms.txt), with a fix for every finding.

**Status: early.** Install with the script below; there is no hosted instance, and the GitHub Action runs from `main`.

Levelset checks the things agents run into: WebMCP tools, MCP servers, x402 payment challenges, `llms.txt`,
`robots.txt`, markdown negotiation and basic hygiene. Every finding carries an ID, a severity, a link to the spec
it comes from and a copy-paste fix. The checker reads descriptors only: it never runs a tool, submits a form or
sends a payment.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/demo-dark.svg">
  <img alt="Terminal recording: levelset check: a bare page, then a site with WebMCP tools" src=".github/readme/demo-light.svg">
</picture>

<sub>Two real runs of the CLI from <code>main</code>: example.com without the browser check, then hrabovskyi.online
with Chromium, whose WebMCP tools are scored too. Each line under the score is a fix and the points it adds.</sub>

## Install

```
curl -fsSL https://github.com/Egoushka/levelset/releases/latest/download/install.sh | sh
```

The script picks the archive for your OS and CPU from the latest release, checks its sha256 and puts `levelset` in
`~/.local/bin` (`INSTALL_DIR` changes that, `VERSION=v0.1.0` pins a release).

First run:

```
levelset check https://example.com --no-browser
levelset --version
```

Something wrong? `levelset doctor` prints a redacted report (version, platform, which settings are set, checks) to
paste into an issue. It sends nothing anywhere.

## Quickstart

You need the .NET 10 SDK and git. This builds the CLI and checks example.com without a browser; no account, no token.

```sh
git clone --depth 1 https://github.com/Egoushka/levelset && cd levelset
dotnet build src/Levelset.Cli -c Release -o out
out/levelset check https://example.com --no-browser --format text
```

Drop `--no-browser` to add the WebMCP check: it needs a Chrome or Chromium on the machine
(`LEVELSET_CHROME_PATH` points at one). Without `--format text`, piped output is the agent JSON described below.

### Web page, API and MCP server

`dotnet run --project src/Levelset.Web` serves the check page and these endpoints:

```text
GET /api/v1/check?url=https://example.com      # JSON, schema levelset/v1
POST /mcp                                      # MCP, tool check_site(url)
```

## What it does

- **Scores five categories.** WebMCP, MCP, x402, discovery and hygiene, each out of 100, weighted into one total
  ([How it scores](#how-it-scores)).
- **Gives a fix per finding.** A copy-paste snippet, the spec it comes from, the points it adds, and a prompt a coding
  agent can apply ([Fixes an agent can apply](#fixes-an-agent-can-apply)).
- **Runs where your site is.** A CLI, a web page with an API and an MCP tool, and a GitHub Action that gates a pull
  request on a score or on new findings against a baseline.

## What it does not do

- It never runs a tool, submits a form or sends a payment: it reads descriptors only.
- It does not sign in: it has no cookie or header option, so a page behind a login is scored as an anonymous agent
  sees it.
- It is not hosted anywhere today: no public instance, no account.

## The report

`GET /api/v1/check` and `--json <file>` return:

```json
{ "schema": "levelset/v1", "url": "...", "score": 78, "grade": "B",
  "categories": { "webmcp": 82, "mcp": null, "x402": null, "discovery": 70, "hygiene": 95 },
  "findings": [ { "id": "WM-020", "severity": "error", "target": "tool:delete_note", "message": "...",
                  "fix": { "text": "...", "snippet": "...", "dotnet": "..." }, "spec": "https://..." } ],
  "passed": ["DISC-001"], "browser": { "mode": "shim", "chrome": "..." }, "durationMs": 7400 }
```

## How it scores

Each category starts at 100. A failing check costs once, whatever the number of tools it hit: an error 12, a
warning 4, info 0; a check backed by a draft or vendor spec costs at most 3 (all WebMCP checks are draft). The total
is the weighted mean of the categories that apply: WebMCP 30, MCP 20, x402 15 (only when the site has a paid
surface), Discovery 25, Hygiene 10. A category with nothing to check has no score and its weight goes to the rest.

## Fixes an agent can apply

Every finding carries `gain`, the points of the total that fixing its check adds, and `fix.prompt`, an instruction a
coding agent can apply (the site, the check, where it failed, the fix, a snippet, the spec and a done condition). The
report also has `fixes`: one entry per failing check, ranked by gain, with a prompt each.

The agent format is the same data, smaller: grade, decision (`passed` is false when any error-level finding exists),
each category with its grade and weight, the ranked fixes and one prompt covering the top ten.

| Where | How |
|---|---|
| API | `GET /api/v1/check?url=...&format=agent` |
| MCP | `check_site` with `{"url": "...", "format": "agent"}` |
| CLI | `levelset check <url> --format agent`; JSON is the default when stdout is piped, `--agent <file>` writes it |
| Action | output `agent-report` is the file path; the PR comment lists points per new finding and a prompt for them |
| Badge | `GET /badge.svg?url=...` returns an SVG with the grade; link it to `/?url=...` |

Spec and acceptance checks: [docs/specs/agent-output.md](docs/specs/agent-output.md).

## Checks

| Category | IDs |
|---|---|
| WebMCP (browser) | WM-001 tools found, WM-002 `document.modelContext`, WM-010 name, description, execute, WM-011 input schema, WM-012 description quality, WM-013 property descriptions, WM-014 output schema, WM-020 state-changing tool marked consequential, WM-021 auto-submitting form, WM-022 read-only contradiction, WM-023 untrusted content hint, WM-030 more than 40 tools, WM-033 late registration |
| MCP | MCP-001 discovery, MCP-002 initialize, MCP-003 card matches tools, MCP-010 tools/list, MCP-011 descriptions, MCP-012 annotations, MCP-013 payload size, MCP-020 destructive tool on an open server, MCP-021 foreign Origin, MCP-030 OAuth metadata |
| x402 | X4-001 paid surface, X4-010 PaymentRequired v2, X4-011 accepts entries, X4-012 price sanity, X4-013 known asset, X4-020 facilitator supports the pair, X4-021 resource description, X4-030 testnet |
| Discovery | DISC-001 llms.txt, DISC-002 llms-full.txt, DISC-003 llms-txt link, DISC-010 robots.txt, DISC-011 Content Signals, DISC-020 markdown negotiation, DISC-021 sitemap, DISC-030 API catalog, DISC-031 agent card, DISC-040 server-rendered content, DISC-041 JSON-LD |
| Hygiene | HYG-001 HTTPS and mixed content, HYG-002 bot challenge, HYG-004 response time |

WebMCP detection loads the page in headless Chrome with a recorder injected before any page script. If the browser
has no `document.modelContext`, the recorder supplies one that only records descriptors, so detection does not
depend on Chrome's rollout stage. It never calls a tool and never submits a form.

## Safe fetching

Every request goes through one fetcher that resolves the name itself, refuses loopback, private, link-local and
tailnet addresses on every connection (so redirects are covered), caps bodies at 5 MB and time at 15 seconds. The
browser blocks the same addresses and downloads. The hosted service refuses local targets; run the Action for those.

## GitHub Action

Runs the engine inside your runner, so private and localhost sites are free and nothing leaves your CI. No account
and no token. There is no release tag yet, so the Action runs from `main`; pin a commit SHA if you want it to hold
still.


```yaml
- uses: Egoushka/levelset@main
  with:
    url: http://127.0.0.1:5080/
    start-command: dotnet run --project src/MySite --urls http://127.0.0.1:5080
    fail-below: 75          # absolute floor
    fail-on-drop: 3         # points lost against the baseline
    fail-on: error          # a new finding at this level fails (error, warning, none)
    baseline: levelset-baseline.json
```

Create the baseline once with `update-baseline: true` (or `levelset check <url> --update-baseline`) and commit the
file. After that only new findings fail the run; findings already in the baseline do not. On pull requests the Action
posts one comment with the new and fixed findings (it needs `pull-requests: write`; without it the result stays in the
job summary). The WebMCP check uses the Chrome on the runner; set `browser: none` to skip it. The same thing runs
locally as `dotnet run --project src/Levelset.Cli -- check <url> --fail-below 75`.

More in [docs/guide/github-action.md](docs/guide/github-action.md).

## Levelset on itself

`DogfoodTests` starts the site, scans it with the real engine and Chrome, and requires a score of 100. A change that
loses points fails CI.

## Free and paid

Essentials are free and stay free: the web check, every catalog check, fix hints, JSON output, and the GitHub
Action, which runs in your own CI, so private and localhost sites cost nothing and nothing leaves your runner.
If a hosted scanner for private sites comes, that part will be paid, because it runs on a server.

## Develop

```
dotnet build
dotnet test   # browser tests find a Chrome or Chromium on the machine (LEVELSET_CHROME_PATH to point at one)
```

Set `LEVELSET_CHROME_PATH` to use a Chrome or Chromium binary you already have, or `LEVELSET_CHROME_CHANNEL=chrome`
for installed stable Chrome.

## Docs

Guides in [docs/guide](docs/guide/index.md): [quickstart](docs/guide/quickstart.md), [checks](docs/guide/checks.md),
[configuration](docs/guide/configuration.md), [GitHub Action](docs/guide/github-action.md),
[how it works](docs/guide/how-it-works.md), [troubleshooting](docs/guide/troubleshooting.md).

Related: [Handrail](https://github.com/Egoushka/handrail) is the .NET library for exposing WebMCP tools; Levelset
suggests it as the fix on .NET sites.

## Help and feedback

Found a bug or want a check: [open an issue](https://github.com/Egoushka/levelset/issues/new/choose). Questions and
ideas: [Discussions](https://github.com/Egoushka/levelset/discussions).

## License

Source-available under [FSL-1.1-ALv2](LICENSE.md): use it, modify it, self-host it; each release becomes Apache 2.0
two years after it ships. Contributions need a DCO sign-off, see [CONTRIBUTING.md](CONTRIBUTING.md).
