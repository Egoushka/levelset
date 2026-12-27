---
title: How it works
description: How Levelset builds the score, how it finds WebMCP tools, and what its fetcher refuses to do.
order: 6
section: Concepts
---

## The score

Each category starts at 100. A failing check costs points once, no matter how many tools it hit:

| Severity | Cost |
|---|---|
| error | 12 |
| warning | 4 |
| info | 0 |

A check backed by a draft or vendor spec costs at most 3. All WebMCP checks are draft.

The total is the weighted mean of the categories that apply:

| Category | Weight |
|---|---|
| WebMCP | 30 |
| MCP | 20 |
| x402 | 15, only when the site has a paid surface |
| Discovery | 25 |
| Hygiene | 10 |

A category with nothing to check has no score (`null` in the report) and its weight goes to the others. The grade is A for 90 and up, B for 75, C for 60, D for 40, F below.

Each finding also carries `gain`: the points the total would rise if that check passed. The `fixes` list ranks failing checks by gain, then severity, then ID. The agent format adds one combined prompt for the top 10 fixes.

## Where to get the fixes

| Where | How |
|---|---|
| API | `GET /api/v1/check?url=...&format=agent` |
| MCP | `check_site` with `{"url": "...", "format": "agent"}` |
| CLI | `levelset check <url> --format agent`; JSON is the default when stdout is piped, `--agent <file>` writes it |
| Action | output `agent-report` is the file path; the pull request comment lists points per new finding and a prompt for them |
| Badge | `GET /badge.svg?url=...` returns an SVG with the grade; link it to `/?url=...` |

Spec and acceptance checks: [agent-output.md](../specs/agent-output.md).

## How WebMCP tools are found

Levelset loads the page in headless Chrome and injects a recorder before any page script runs. If the browser has no `document.modelContext`, the recorder supplies one that only records descriptors, so detection does not depend on how far Chrome has rolled the feature out. It waits for the page to load and settle, reads what was registered, and closes the browser. It never calls a tool, clicks, types or submits.

The browser blocks the same addresses as the fetcher, denies downloads and closes any extra pages a site opens.

## Safe fetching

Every request goes through one fetcher. It:

- resolves the name itself and refuses loopback, private, link-local and tailnet addresses on every connection, so redirects are covered,
- caps a body at 5 MB and a request at 15 seconds.

The hosted server and the web page refuse local targets. The CLI and the Action allow them unless you pass `--public-only`, because they run in your own environment.

## Levelset on itself

A test starts the Levelset site, scans it with the real engine and Chrome, and requires a score of 100. A change that loses points fails CI.

## What stays free

The web check, every catalog check, fix hints, JSON output and the GitHub Action are free. A hosted scanner for private sites does not exist; if it comes, it will be paid, because it runs on a server the project pays for.
