---
title: Levelset
description: Score a website out of 100 for AI-agent readiness, with a copy-paste fix for each finding. Web page, API, MCP tool, CLI and GitHub Action.
order: 1
section: Get started
---

Levelset checks how ready a website is for AI agents. You give it a URL. It returns a score out of 100, a letter grade (A to F) and a list of findings. Each finding has an ID, a severity, a link to the spec it comes from and a fix you can copy.

It looks at the things an agent runs into:

- WebMCP tools the page registers in the browser. WebMCP is a draft way for a web page to offer tools to an agent.
- An MCP server the site advertises. MCP is the Model Context Protocol.
- x402 payment challenges (HTTP 402 answers that ask for a payment).
- `llms.txt`, `robots.txt`, sitemap and markdown versions of pages.
- Basic hygiene: HTTPS, bot challenges, response time.

## Who it is for

- A developer who builds a site that agents will read or call, and wants to know what to fix first.
- A team that wants a CI gate: fail the build when the score drops or a new error appears.
- A coding agent: the report has an agent format with ranked fixes and a ready prompt for each one.

## What it is not

- It does not run your tools. It never calls a WebMCP or MCP tool, never submits a form and never sends a payment. It reads descriptors and challenges only.
- It is not a security scanner or a load test.
- It is not a crawler. It checks one site address and the well-known files next to it.

## How to use it

| You want | Read |
|---|---|
| Run a check in two minutes | [Quickstart](quickstart.md) |
| Fail a pull request when the site gets worse | [GitHub Action](github-action.md) |
| Every flag, input, setting and API field | [Configuration](configuration.md) |
| What each check ID means | [Checks](checks.md) |
| How the score is built and what is fetched | [How it works](how-it-works.md) |
| Something went wrong | [Troubleshooting](troubleshooting.md) |

## Licence

Source-available under FSL-1.1-ALv2: use it, modify it, self-host it. Each release becomes Apache 2.0 two years after it ships. See [LICENSE.md](../../LICENSE.md).

## Report a problem

Open an issue at <https://github.com/Egoushka/levelset/issues/new/choose>. Include:

- the Levelset version or commit, and how you ran it (web page, API, CLI or Action),
- your operating system and, for browser findings, the Chrome version,
- the exact command or URL you checked (a public URL, or a description if it is private),
- the output, including the exit code.
