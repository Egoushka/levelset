#!/usr/bin/env bash
# Clean-install check: installs levelset from its latest published GitHub release the way a stranger would
# (fresh HOME, empty working directory, bare PATH, nothing from this checkout), runs it once and runs `levelset doctor`.
# Exit 0 only when every step worked. A repo with no release yet fails: there is nothing to install.
# Optional: GH_TOKEN (raises the GitHub API rate limit; the repo is public and works without it).
set -euo pipefail

repo=Egoushka/levelset
binary=levelset

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
export HOME="$work/home" INSTALL_DIR="$work/home/.local/bin"
mkdir -p "$HOME" "$work/cwd"
cd "$work/cwd"
# keep the system tools the installer itself needs; nothing of the repo or the caller's own bin directories
export PATH=/usr/local/bin:/usr/bin:/bin
command -v curl >/dev/null || { echo "outsider: curl is required on the bare machine" >&2; exit 1; }

auth=()
[ -n "${GH_TOKEN:-}" ] && auth=(-H "Authorization: Bearer $GH_TOKEN")

body=$(curl -sS ${auth[@]+"${auth[@]}"} -H "Accept: application/vnd.github+json" -w '\n%{http_code}' "https://api.github.com/repos/$repo/releases/latest") \
  || { echo "outsider: could not reach the GitHub API" >&2; exit 1; }
code=${body##*$'\n'}
body=${body%$'\n'*}
case "$code" in
  200) ;;
  404) echo "outsider: FAIL: $repo has no published release, so there is nothing to install" >&2; exit 1 ;;
  *) echo "outsider: FAIL: the releases API answered HTTP $code (rate limit? set GH_TOKEN)" >&2; exit 1 ;;
esac
tag=$(printf '%s' "$body" | sed -n 's/.*"tag_name": *"\([^"]*\)".*/\1/p' | head -n 1)
[ -n "$tag" ] || { echo "outsider: FAIL: the latest release has no tag" >&2; exit 1; }
echo "outsider: installing $binary $tag from $repo"

curl -fsSL "https://github.com/$repo/releases/download/$tag/install.sh" -o "$work/install.sh" \
  || { echo "outsider: FAIL: release $tag has no install.sh asset" >&2; exit 1; }
sh "$work/install.sh"

export PATH="$INSTALL_DIR:$PATH"
command -v "$binary" >/dev/null || { echo "outsider: FAIL: $binary is not on PATH after install" >&2; exit 1; }

version=$("$binary" --version)
echo "$version"
case "$version" in
  "$binary "*) ;;
  *) echo "outsider: FAIL: unexpected --version output" >&2; exit 1 ;;
esac

# first run: score a public page; --fail-on none keeps this about the tool working, not about the page's score
"$binary" check https://example.com --no-browser --fail-on none --format text
"$binary" doctor
echo "outsider: OK"
