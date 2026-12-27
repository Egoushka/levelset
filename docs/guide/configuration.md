---
title: Configuration
description: Every CLI flag, GitHub Action input, environment variable, web setting and API field of Levelset.
order: 4
section: Reference
---

## CLI

```text
levelset check <url> [options]
```

From a source checkout the command is `dotnet run --project src/Levelset.Cli -- check <url> [options]`.

| Option | Meaning |
|---|---|
| `--fail-below <n>` | Fail when the score is under `n`. Default 0. |
| `--fail-on-drop <n>` | Fail when the score fell by more than `n` points against the baseline. Off by default. |
| `--fail-on <level>` | Fail on a new finding at this level or above: `error` (default), `warning` or `none`. |
| `--baseline <file>` | Baseline file. Default `levelset-baseline.json`. It is read when it exists. |
| `--update-baseline` | Write the current result to the baseline file and exit 0. |
| `--json <file>` | Write the full report. |
| `--markdown <file>` | Write the table of new and fixed findings. |
| `--agent <file>` | Write the agent format: ranked fixes with a prompt each. |
| `--format <text\|agent>` | What to print. Default is `text` on a terminal and agent JSON when output is redirected. |
| `--mcp <url>` | MCP endpoint to check when the site does not advertise one. |
| `--paid-path <path>` | Path to probe for an x402 402 challenge. Repeat the option for several paths. |
| `--facilitator <url>` | x402 facilitator address for the `/supported` check. |
| `--no-browser` | Skip the WebMCP browser check. |
| `--public-only` | Refuse localhost and private addresses. By default the CLI allows them, because it runs in your own CI. |

`--help` prints this list. With an agent-format run the JSON goes to standard output and the one-line summary to standard error.

Exit codes:

| Code | Meaning |
|---|---|
| 0 | Passed (or a baseline was written). |
| 1 | The gate failed. The reasons are printed. |
| 2 | Levelset could not run: a bad option, an unreadable baseline, a URL that is not absolute http or https. |

When the CLI runs inside GitHub Actions it also writes `score`, `grade` and `passed` to `GITHUB_OUTPUT` and the markdown table to `GITHUB_STEP_SUMMARY`, if those variables are set.

## GitHub Action inputs

Set under `with:` for `Egoushka/levelset@v0.1.1`. See [GitHub Action](github-action.md) for use.

| Input | Default | Meaning |
|---|---|---|
| `url` | required | Address to check. Use a localhost address with `start-command`. |
| `start-command` | empty | Command that starts your site in the background. Leave empty for a deployed site. |
| `wait-seconds` | `60` | How long to wait for the `url` to answer after `start-command`. |
| `fail-below` | `0` | Fail when the score is under this number. |
| `fail-on-drop` | empty | Fail when the score lost more than this many points against the baseline. Empty turns it off. |
| `fail-on` | `error` | Fail on a new finding at this level: `error`, `warning` or `none`. |
| `baseline` | `levelset-baseline.json` | Baseline file. A missing file means no baseline. |
| `update-baseline` | `false` | Write the result to the baseline file instead of gating. Commit the file yourself. |
| `mcp-endpoint` | empty | MCP endpoint to check when the site does not advertise one. |
| `paid-path` | empty | Path to probe for an x402 402 challenge. |
| `facilitator` | empty | x402 facilitator address for the `/supported` check. |
| `browser` | `chrome` | `chrome` uses the Chrome on the runner for the WebMCP check; `none` skips it. |
| `comment` | `true` | Post the new and fixed findings as a pull request comment. Needs `pull-requests: write`. |

Outputs: `score`, `grade`, `agent-report`.

## Environment variables

| Variable | Meaning |
|---|---|
| `LEVELSET_CHROME_PATH` | Path to the Chrome or Chromium binary to use for the WebMCP check. |
| `PLAYWRIGHT_BROWSERS_PATH` | Folder of browsers downloaded by Playwright, used when no installed browser is found. |
| `LEVELSET_CHROME_CHANNEL` | Set to `chrome` to prefer an installed stable Google Chrome. The Action sets it from its `browser` input. |

With neither set, Levelset looks for `google-chrome-stable`, `google-chrome`, `chromium`, `chromium-browser`, `chrome`, `chrome.exe` or `msedge` on `PATH`, then in the usual install folders on macOS and Windows, then for the newest browser Playwright already downloaded (in `PLAYWRIGHT_BROWSERS_PATH`, its default cache folders, or an `ms-playwright` folder beside a `PATH` folder). It never downloads a browser. When it finds none, the report says which variable to set.

## Web server settings

`src/Levelset.Web` reads these ASP.NET Core settings. Set them with a command-line argument (`--Levelset:DailyLimit=0`), an environment variable (`Levelset__DailyLimit=0`) or `appsettings.json`.

| Setting | Default | Meaning |
|---|---|---|
| `Levelset:DailyLimit` | `10` | Scans per client address per day (UTC). `0` turns the limit off. |
| `Levelset:CacheSeconds` | `600` | How long a result is cached per URL. `0` turns caching off. |
| `Levelset:MaxConcurrent` | `2` | Scans that run at the same time. |
| `Levelset:AllowPrivate` | `false` | Allow localhost and private targets. Leave it off on a server that others can reach. |

Use `--urls http://127.0.0.1:5080` to choose the listening address.

## HTTP API

| Route | Meaning |
|---|---|
| `GET /api/v1/check?url=<url>` | The full JSON report, schema `levelset/v1`. |
| `GET /api/v1/check?url=<url>&format=agent` | The agent format, schema `levelset-agent/v1`. |
| `GET /badge.svg?url=<url>` | An SVG badge with the score. An address that was refused or limited shows an "unknown" badge. |
| `POST /mcp` | MCP endpoint with one tool, `check_site`. |
| `GET /.well-known/mcp/server-card.json` | The server card for that endpoint. |

Errors come back as `{ "error": "<message>" }` with the status code in the table of [Troubleshooting](troubleshooting.md). A `format` other than `full` or `agent` is a 400.

## Report fields

The `levelset/v1` report has `schema`, `url`, `score`, `grade`, `categories` (`webmcp`, `mcp`, `x402`, `discovery`, `hygiene`; `null` when a category had nothing to check), `findings`, `passed` (IDs of checks that passed), `browser` (`mode` and `chrome`, or `null` when the browser check did not run), `durationMs` and `fixes`.

Each finding has `id`, `severity` (`error`, `warning` or `info`), `target`, `message`, `fix` (`text`, and when present `snippet`, `dotnet` and `prompt`), `spec` and `gain`, the points the score would rise if it were fixed.

## MCP tool

`check_site` takes `url` (required) and `format` (`full`, the default, or `agent`). It is marked read-only. An unknown `format` returns the JSON-RPC error `format must be full or agent`.
