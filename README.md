<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/banner-dark.svg">
  <img alt="levelset: Score a site out of 100 for how ready it is for AI agents (WebMCP, MCP, x402, llms.txt), with a fix for every finding." src=".github/readme/banner-light.svg" width="100%">
</picture>

<p>
  <a href="https://github.com/Egoushka/levelset/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/Egoushka/levelset/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE.md"><img alt="Licence: FSL-1.1-ALv2" src="https://img.shields.io/badge/licence-FSL--1.1--ALv2-5f5a51"></a>
</p>

Score a site out of 100 for how ready it is for AI agents (WebMCP, MCP, x402, llms.txt), with a fix for every finding.

**Status: early.** [v0.1.1](https://github.com/Egoushka/levelset/releases) is out: a CLI, a web service you run
yourself and a GitHub Action. There is no hosted instance.

An agent does not look at your page the way a person does. It reads the tools the page registers (WebMCP, a draft way
for a web page to offer functions to an agent), your MCP server (Model Context Protocol, the same idea over HTTP),
your x402 payment challenge (x402 is payment over HTTP status 402), `llms.txt` and `robots.txt`. Levelset reads the
same things and tells you what is wrong, with a fix.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset=".github/readme/demo-dark.svg">
  <img alt="Terminal recording: levelset check: a bare page, then a site with WebMCP tools" src=".github/readme/demo-light.svg">
</picture>

<sub>Two real runs of the CLI from <code>main</code>: example.com without the browser check, then hrabovskyi.online
with Chromium, whose WebMCP tools are scored too. Each line under the score is a fix and the points it adds.</sub>

## See what an agent can do to your site

- **Catch a delete tool that carries no warning.** Levelset reads the tools your page registers in a real browser and
  the tools your MCP server lists, and fails the run when a destructive one carries no warning. Try it on
  [examples/unsafe-notes](examples/unsafe-notes/notes.py), a small app built to fail
  ([below](#worked-example-a-notes-app-that-lets-an-agent-delete)).
- **Hand the fixes to your coding agent.** `--agent fixes.json` writes one prompt per failing check, with the target,
  the change and how to tell it is done. In one test on 10 throwaway fixture sites, an agent given only the combined
  prompt closed 45 of 55 errors and warnings; the static fixtures could not fix the ten markdown negotiation findings
  ([method and result](docs/p02-fix-prompt-test.md)).
- **Stop new problems without fixing the old ones first.** Commit a baseline and CI fails only on findings that were
  not there before. The check runs inside your runner, so a site on `localhost` works and nothing leaves your CI.
- **Read a paid endpoint without paying.** `--paid-path /api/report` reads the 402 challenge and checks its amount,
  asset and network; `--facilitator` asks the payment processor whether it supports the pair
  ([x402 checks](docs/guide/checks.md#x402)).
- **Let an agent check a site itself.** Run the web service and agents get an MCP tool, `check_site`, next to a JSON
  API and an SVG badge with the grade.

## Worked example: a notes app that lets an agent delete

[examples/unsafe-notes](examples/unsafe-notes/notes.py) is one Python file with no dependencies. Its page and its MCP
server both offer `delete_note` without saying that it destroys data. Run these in the cloned repo after the
[Quickstart](#quickstart) build, with Python 3 and Chrome or Chromium on the machine (`LEVELSET_CHROME_PATH` points at
one if it is not found). The tools are only read, so no note is ever touched.

```bash
python3 examples/unsafe-notes/notes.py &
out/levelset check http://127.0.0.1:8750/ --mcp http://127.0.0.1:8750/mcp --format text
```

```text
Levelset 88/100 grade B: failed
  2 new error-level finding(s): MCP-020 tool:delete_note, WM-020 tool:delete_note
  +2.8 MCP-020 An open server exposes no destructive-looking tool
  +1.2 DISC-001 llms.txt exists and is well formed
  +1.2 DISC-010 robots.txt present and deliberate about AI agents
  +1.2 DISC-020 Markdown negotiation
  +1.2 DISC-021 Sitemap referenced and reachable
```

The exit code is 1. `--fixed` serves the same app with `consequentialHint` on the page tool, `destructiveHint: true` on
the MCP tool and a refusal for requests from a foreign origin. Scan it and keep the result as the baseline:

```bash
kill %1; sleep 1
python3 examples/unsafe-notes/notes.py --fixed &
out/levelset check http://127.0.0.1:8750/ --mcp http://127.0.0.1:8750/mcp --format text --update-baseline
```

```text
Baseline written to levelset-baseline.json: score 93
```

Now let the mistake back in. The same scan against the first version fails on the two findings that are new:

```bash
kill %1; sleep 1
python3 examples/unsafe-notes/notes.py &
out/levelset check http://127.0.0.1:8750/ --mcp http://127.0.0.1:8750/mcp --format text --agent fixes.json
```

```text
  2 new error-level finding(s): MCP-020 tool:delete_note, WM-020 tool:delete_note
```

`fixes.json` ranks what to do first. This is `.fixes[0].prompt`, ready to paste into a coding agent:

```text
Fix MCP-020 (An open server exposes no destructive-looking tool) for http://127.0.0.1:8750/.
- tool:delete_note: looks destructive, the server is unauthenticated and destructiveHint is not set
What to do: Require authentication for tools that delete, pay or send, or mark them destructiveHint: true so clients ask first.
Reference: https://modelcontextprotocol.io/specification/2025-06-18
Done when `levelset check http://127.0.0.1:8750/` no longer reports MCP-020.
```

Pass your `--mcp` address again when you verify: the prompt's last line leaves it out. Stop the app with `kill %1`.

### The same gate on every pull request

```yaml
- uses: Egoushka/levelset@v0.1.1
  with:
    url: http://127.0.0.1:5080/
    start-command: dotnet run --project src/MySite --urls http://127.0.0.1:5080
    fail-below: 75          # absolute floor
    fail-on-drop: 3         # points lost against the baseline
    fail-on: error          # a new finding at this level fails (error, warning, none)
    baseline: levelset-baseline.json
```

Commit the baseline once. On pull requests the Action posts one comment with the new and fixed findings (it needs
`pull-requests: write`). [GitHub Action guide](docs/guide/github-action.md).

## Quickstart

You need the .NET 10 SDK and git. This builds the CLI and checks example.com without a browser; no account, no token.

```sh
git clone --depth 1 https://github.com/Egoushka/levelset && cd levelset
dotnet build src/Levelset.Cli -c Release -o out
out/levelset check https://example.com --no-browser --format text
```

Drop `--no-browser` to add the WebMCP check: it needs a Chrome or Chromium on the machine
(`LEVELSET_CHROME_PATH` points at one). Without `--format text`, piped output is JSON for an agent.

### Or install the released binary

No .NET needed:

```text
curl -fsSL https://github.com/Egoushka/levelset/releases/latest/download/install.sh | sh
levelset check https://example.com --no-browser
```

The script picks the archive for your OS and CPU, checks its sha256 and puts `levelset` in `~/.local/bin`
(`INSTALL_DIR` changes that, `VERSION=v0.1.1` pins a release). `levelset doctor` prints a redacted report to paste into
an issue; it sends nothing anywhere.

### Web page, API and MCP server

`dotnet run --project src/Levelset.Web` serves the check page and these endpoints:

```text
GET /api/v1/check?url=https://example.com      # full JSON report; &format=agent for ranked fixes
GET /badge.svg?url=https://example.com         # grade badge
POST /mcp                                      # MCP, tool check_site(url)
```

This service refuses local and private addresses. The CLI and the Action accept them.

## What it does

1. Fetches the page, its discovery files and, when there is one, the MCP server and the 402 challenge, all through one
   fetcher that limits response size and time.
2. Loads the page in headless Chrome with a recorder injected before any page script, and reads which WebMCP tools
   get registered ([how it works](docs/guide/how-it-works.md)).
3. Scores five categories: WebMCP, MCP, x402, discovery and hygiene, each out of 100, weighted into one total and a
   grade from A to F. A category with nothing to check gives its weight to the others.
4. Gives every finding an ID, a severity, a link to the spec it comes from, a fix and the points the fix adds
   ([all checks](docs/guide/checks.md)).

Levelset scores 100 on its own site, and a test fails CI if a change loses a point.

## What it does not do

- It never runs a tool, submits a form or sends a payment: it reads descriptors only. So it cannot tell you whether a
  tool works, or whether a tool marked safe is safe.
- It does not sign in: there is no cookie or header option, so a page behind a login is scored as an anonymous agent
  sees it.
- It judges some things by name. A noun that looks like a verb (`get_post`, `find_order`) can be flagged as a write
  ([#22](https://github.com/Egoushka/levelset/issues/22)).
- The WebMCP checks follow a draft spec, so each costs at most 3 points.
- It is not hosted anywhere today: no public instance, no account.

## Where it is going

| Direction | State | Source |
|---|---|---|
| Gate a pull request with a baseline, and hand the findings to a coding agent | Works today | [Action guide](docs/guide/github-action.md) |
| Stop flagging `get_post` and similar names as writes | Planned | [#22](https://github.com/Egoushka/levelset/issues/22) |
| A clearer WM-022 fix: mark the tool consequential, not only drop the read-only hint | Planned | [fix prompt test, follow-ups](docs/p02-fix-prompt-test.md#follow-ups) |
| Test the markdown negotiation fix prompt on a server that can negotiate | Planned | [fix prompt test, follow-ups](docs/p02-fix-prompt-test.md#follow-ups) |
| A hosted scanner for private sites; it would be paid, the checks stay free | Idea | [what stays free](docs/guide/how-it-works.md#what-stays-free) |

## Docs

Guides in [docs/guide](docs/guide/index.md): [quickstart](docs/guide/quickstart.md), [checks](docs/guide/checks.md),
[configuration](docs/guide/configuration.md), [GitHub Action](docs/guide/github-action.md),
[how it works](docs/guide/how-it-works.md), [troubleshooting](docs/guide/troubleshooting.md).

To work on Levelset: `dotnet build` and `dotnet test` (browser tests need Chrome or Chromium), see
[CONTRIBUTING.md](CONTRIBUTING.md).

Related: [Handrail](https://github.com/Egoushka/handrail) is the .NET library for exposing WebMCP tools; Levelset
suggests it as the fix on .NET sites.

## Help and feedback

Found a bug or want a check: [open an issue](https://github.com/Egoushka/levelset/issues/new/choose). Questions and
ideas: [Discussions](https://github.com/Egoushka/levelset/discussions).

## License

Source-available under [FSL-1.1-ALv2](LICENSE.md): use it, modify it, self-host it; each release becomes Apache 2.0
two years after it ships. Contributions need a DCO sign-off, see [CONTRIBUTING.md](CONTRIBUTING.md).
