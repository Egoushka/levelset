---
title: GitHub Action
description: Run Levelset in your own CI, gate on a score or on new findings, keep a baseline file and get a pull request comment.
order: 3
section: Guides
---

The Action builds Levelset inside your runner and checks your site there. Private and localhost sites work, nothing leaves your CI, and there is no account or token.

## Check a deployed site

```yaml
- uses: Egoushka/levelset@v0.1.1
  with:
    url: https://example.com/
    fail-below: 75
```

## Check a site started in the job

Give a `start-command` that starts the site in the background. The Action waits until the `url` answers.

```yaml
- uses: Egoushka/levelset@v0.1.1
  with:
    url: http://127.0.0.1:5080/
    start-command: dotnet run --project src/MySite --urls http://127.0.0.1:5080
    fail-below: 75
    fail-on-drop: 3
    fail-on: error
    baseline: levelset-baseline.json
```

The runner needs `curl` (it uses it to wait for the site) and Chrome for the WebMCP check. The Action installs the .NET SDK itself (`actions/setup-dotnet`, version `10.0.x`).

## Create a baseline

A baseline records the findings you already have, so only new ones fail the run.

1. Run the Action once with `update-baseline: true`. It writes the file named by `baseline` (default `levelset-baseline.json`) and does not gate.
2. Commit that file yourself. The Action does not commit.
3. Remove `update-baseline`. From now on a finding already in the file does not fail the run. Findings are matched by check ID and target.

The CLI does the same: `levelset check <url> --update-baseline`.

## What fails the run

A run fails when any of these is true:

- the score is below `fail-below`,
- the score fell by more than `fail-on-drop` points against the baseline (needs a baseline file),
- there is a new finding at the `fail-on` level or above (`error` by default, `warning`, or `none` to turn this off).

Info findings never count.

## Pull request comment

On a pull request the Action posts one comment with the new and fixed findings. It edits its last comment instead of adding more. It needs `pull-requests: write`:

```yaml
permissions:
  pull-requests: write
```

Without it the comment is skipped with a notice and the same table is in the job summary. Set `comment: "false"` to turn the comment off.

## Outputs

Use them with a step `id`:

| Output | Meaning |
|---|---|
| `score` | the score out of 100 |
| `grade` | the letter grade |
| `agent-report` | path to the agent-format JSON: ranked fixes, each with a prompt for a coding agent |

All inputs are listed in [Configuration](configuration.md).
