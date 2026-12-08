---
title: Checks
description: The catalog of Levelset checks by ID, with the default severity of each and what it looks for.
order: 5
section: Reference
---

Every check has an ID, a default severity, a link to its spec and a fix hint. The report shows them with each finding. Severity is `error`, `warning` or `info`. A check backed by a draft or vendor spec costs at most 3 points, whatever its severity. See [How it works](how-it-works.md) for the scoring.

## WebMCP

These checks need the browser. Without Chrome they do not run.

| ID | Severity | What it checks |
|---|---|---|
| WM-001 | info | The page exposes WebMCP tools. |
| WM-002 | warning | Tools are registered on `document.modelContext`. |
| WM-010 | error | Each tool has a valid name, a description and an `execute` function. |
| WM-011 | error | `inputSchema` is valid JSON Schema. |
| WM-012 | warning | Descriptions say what the tool does. |
| WM-013 | warning | Every property has a description. |
| WM-014 | warning | Tools that return data declare an `outputSchema`. |
| WM-020 | error | A state-changing tool is marked consequential. |
| WM-021 | error | A state-changing form does not auto-submit. |
| WM-022 | warning | `readOnlyHint` does not contradict the tool name. |
| WM-023 | warning | Tools that return user content set `untrustedContentHint`. |
| WM-030 | warning | No more than 40 tools on a page. |
| WM-033 | warning | Tools are registered within 5 seconds of load. |

## MCP

| ID | Severity | What it checks |
|---|---|---|
| MCP-001 | info | An MCP server is discoverable. |
| MCP-002 | error | The endpoint answers `initialize` with a supported protocol version. |
| MCP-003 | warning | The server card matches the live `tools/list`. |
| MCP-010 | error | `tools/list` returns tools with a description and a valid `inputSchema`. |
| MCP-011 | warning | Tool descriptions say what the tool does. |
| MCP-012 | warning | Tools carry annotations consistent with their names. |
| MCP-013 | warning | `tools/list` stays small (under 20 KB and 40 tools). |
| MCP-020 | error | An open server exposes no destructive-looking tool. |
| MCP-021 | warning | A foreign `Origin` is rejected. |
| MCP-030 | info | OAuth protected-resource metadata. |

Use `--mcp <url>` (or the Action input `mcp-endpoint`) when the site does not advertise its server.

## x402

These run only when the site has a paid surface (X4-001). Use `--paid-path` and `--facilitator` to point at one.

| ID | Severity | What it checks |
|---|---|---|
| X4-001 | info | A paid surface is detected. |
| X4-010 | error | The 402 parses as a v2 PaymentRequired. |
| X4-011 | error | Each `accepts` entry is complete and valid. |
| X4-012 | warning | The USDC price is sane. |
| X4-013 | error | The asset is a known contract for its network. |
| X4-020 | error | The facilitator supports the offered scheme and network. |
| X4-021 | warning | The challenge says what is being bought. |
| X4-030 | info | The network is a testnet. |

## Discovery

| ID | Severity | What it checks |
|---|---|---|
| DISC-001 | warning | `llms.txt` exists and is well formed. |
| DISC-002 | info | `llms-full.txt` is present. |
| DISC-003 | info | `llms.txt` is advertised in a header or link tag. |
| DISC-010 | warning | `robots.txt` is present and deliberate about AI agents. |
| DISC-011 | info | Content Signals in `robots.txt`. |
| DISC-020 | warning | Markdown negotiation. |
| DISC-021 | warning | A sitemap is referenced and reachable. |
| DISC-030 | info | An API catalog. |
| DISC-031 | info | An A2A agent card or `agents.json`. |
| DISC-040 | warning | Main content is in the server-rendered HTML. |
| DISC-041 | warning | Structured data (JSON-LD). |

## Hygiene

| ID | Severity | What it checks |
|---|---|---|
| HYG-001 | error | HTTPS is valid and the page has no mixed content. |
| HYG-002 | warning | A plain agent fetch is not stopped by a bot challenge. |
| HYG-004 | warning | The main document answers in under 3 seconds. |
