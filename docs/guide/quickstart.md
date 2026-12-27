---
title: Quickstart
description: Check a site with the web API or the command line, read the result, and know that it worked.
order: 2
section: Get started
---

You can install the released binary with the script in the [README](../../README.md#or-install-the-released-binary), or build from source. There is no hosted instance. This guide takes the source route, which needs the .NET SDK.

## Prerequisites

- .NET SDK 10.0.100 or newer (`global.json` pins `10.0.100` and rolls forward to later feature bands).
- For the WebMCP check: a Chrome or Chromium on the machine. Levelset does not download one. Without it the WebMCP check does not run and the rest still does.
- `git` to clone the repository.

## Install

```bash
git clone https://github.com/Egoushka/levelset.git
cd levelset
dotnet build
```

## Run a check from the command line

```bash
dotnet run --project src/Levelset.Cli -- check https://example.com --format text
```

Add `--no-browser` to skip the WebMCP check when no Chrome is installed. To check a site on your own machine, give its address; the CLI allows localhost and private addresses by default.

The output is one line and up to five top fixes:

```text
Levelset 78/100 grade B: passed
  +4.0 DISC-001 llms.txt exists and is well formed
```

(The numbers depend on the site.)

## Run the web page and API

```bash
dotnet run --project src/Levelset.Web
```

The command prints the address it listens on. Open it in a browser and paste a URL, or call the API:

```bash
curl "http://localhost:<port>/api/v1/check?url=https://example.com"
```

The reply is JSON with `"schema": "levelset/v1"`. Add `&format=agent` for the smaller agent format with ranked fixes.

A server you run yourself refuses local and private targets unless you turn that on. See [Configuration](configuration.md).

## How you know it worked

- The CLI prints `Levelset <score>/100 grade <letter>: passed` (or `failed`) and exits with 0 (passed), 1 (a gate failed) or 2 (it could not run).
- The API answers 200 with a `score` between 0 and 100 and a `findings` list.
- With no Chrome, the CLI prints `warning: the browser check did not run` and the `browser` field of the report is `null`. The run still counts; fix this only if you need the WebMCP result.

If something else happens, see [Troubleshooting](troubleshooting.md).

## Next

- Gate your CI with the [GitHub Action](github-action.md).
- Look up a finding in [Checks](checks.md).
