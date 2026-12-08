---
title: Troubleshooting
description: Fix the common Levelset failures, such as a browser check that did not run, refused local targets, daily limits and Action timeouts.
order: 7
section: Project
---

## The WebMCP check did not run

Symptom: the CLI prints `warning: the browser check did not run`, or a finding `WM-001` on target `browser` says `the browser probe failed: ...`. In the report, `browser` is `null` or its mode is `none`.

Cause: Levelset found no Chrome to drive, Chrome exited before it opened its DevTools port, or the page did not load in time. When no browser is found the message is `No Chrome or Chromium found; install one or set LEVELSET_CHROME_PATH.` Levelset never downloads a browser.

Fix:

- Install Chrome or Chromium, or set `LEVELSET_CHROME_PATH` to the binary.
- To prefer an installed stable Google Chrome, set `LEVELSET_CHROME_CHANNEL=chrome`.
- If you do not need the WebMCP result, pass `--no-browser` (Action: `browser: none`).
- In a container, make sure the Chrome you point to can start there; the message after `the browser probe failed:` is the first line of the error.

## Timeout 15000ms exceeded

Symptom: the browser finding says `Timeout 15000ms exceeded.`

Cause: the page did not finish loading within 15 seconds.

Fix: make the page load faster, or check that the address answers from the machine that runs Levelset.

## The URL must be an absolute http or https address

Symptom: the CLI prints `levelset: the url must be an absolute http or https address` and exits 2. The API answers 400 with `url must be an absolute http or https address`.

Cause: the value has no scheme, or the scheme is not `http` or `https`.

Fix: pass the whole address, for example `https://example.com/`.

## Private and local addresses are not scanned

Symptom: the API answers 400 with `private and local addresses are not scanned by the hosted service; run the GitHub Action in your own CI`. Or a finding says `blocked: <host> resolves to a non-public address`.

Cause: the fetcher refuses loopback, private, link-local and tailnet addresses on every connection, redirects included. The web server also refuses localhost targets unless `Levelset:AllowPrivate` is `true`. The CLI and the Action allow private addresses unless you pass `--public-only`.

Fix:

- For a private or localhost site, use the [GitHub Action](github-action.md) or the CLI in your own environment.
- If you run the web server yourself and need local targets, start it with `--Levelset:AllowPrivate=true`. Do not do this on a server others can reach.
- A public name that redirects to a private address is refused by design.

## The free check allows 10 scans a day per address

Symptom: the API answers 429 with `the free check allows 10 scans a day per address`.

Cause: the web server limits scans per client address per UTC day. Results are cached for 10 minutes, so a repeat of the same URL inside that window does not count.

Fix: wait for the next UTC day, run the CLI or the Action, or on your own server change `Levelset:DailyLimit` (`0` turns the limit off). The number in the message is the configured limit.

## The scan ran out of time

Symptom: the API answers 504 with `the scan ran out of time`.

Cause: a scan has 60 seconds in total on the web server.

Fix: try again; check that the site answers quickly. A slow main document also raises `HYG-004` (answers in under 3 seconds).

## format must be full or agent

Symptom: 400 with `format must be full or agent` from the API, or a JSON-RPC error with code -32602 from the MCP tool.

Fix: use `format=full` or `format=agent`, or leave it out. The CLI takes `--format text` or `--format agent`.

## The CLI exits 2 with a levelset: message

Symptom: `levelset: ...` on standard error and exit code 2.

Causes you can hit, and the fix:

- `--fail-on takes error, warning or none`: use one of those three words.
- `unknown option --x`: check the spelling against [Configuration](configuration.md).
- `<option> needs a value`: the option was last on the line or had no value after it.
- `a url is required`: give the address after `check`.
- `not a levelset baseline file`: the baseline file is not one Levelset wrote. Delete it or write a new one with `--update-baseline`.
- A number option such as `--fail-below` with a value that is not a whole number: the .NET parser's format message is shown.

## The run failed and I do not know why

Symptom: exit code 1, or the Action step is red.

Cause: a gate condition tripped. The reasons are printed, for example `score 62 is below the floor of 75`, `score dropped 5 points against the baseline (allowed 3)` or `2 new error-level finding(s): ...`.

Fix: read the reasons and the new-findings table (job summary or pull request comment). Fix the findings, or accept them by writing a new baseline with `update-baseline: true` and committing it. Findings in the baseline are matched by ID and target, so a changed target counts as new.

## The Action says the site did not answer

Symptom: `::error::<url> did not answer within <n> seconds`, followed by the last 40 lines of the site's log.

Cause: `start-command` did not start a site that answers at `url` within `wait-seconds` (default 60). The Action polls with `curl -fsS`, so an HTTP error status also counts as no answer.

Fix: read the log lines in the step output, fix the start command, make sure the port and address match `url`, or raise `wait-seconds`.

## The Action posted no pull request comment

Symptom: the notice `Could not post the comment (the workflow needs pull-requests: write); the result is in the job summary.`

Cause: the workflow token has no `pull-requests: write`. The comment is also only posted on `pull_request` events, and not when `comment: "false"`.

Fix: add the permission to the job, or read the result in the job summary.

## Report a problem

If none of this fits, open an issue at <https://github.com/Egoushka/levelset/issues/new/choose>. Include:

- the Levelset version or commit and how you ran it (web, API, CLI or Action),
- your operating system and the Chrome version if the problem is a browser finding,
- the command or URL you checked (a description if the site is private),
- the output and the exit code.
