#!/usr/bin/env bash
# Says what a run of test.yml has to do, as outputs that are true or false:
#   code       build and test
#   workflows  lint the workflows
#   release    this push to main merged a release PR
# BASE is the commit to compare HEAD with. Without it, as in a run started by hand, everything runs.
set -uo pipefail

report() { echo "$1=$2" | tee -a "${GITHUB_OUTPUT:-/dev/null}"; }

if [[ -z "${BASE:-}" ]]; then
  report code true
  report workflows true
  report release false
  exit 0
fi

# A diff that cannot be computed counts as changed.
changed() { ! git diff --quiet --no-renames "$BASE" HEAD -- "$@"; }
flag() {
  local name=$1
  shift
  if changed "$@"; then report "$name" true; else report "$name" false; fi
}

flag workflows .github/workflows .github/actions .github/scripts

# Only the release PR changes the manifest. Here a diff that cannot be computed does not count: nothing is published
# by mistake.
release=false
if [[ "$GITHUB_EVENT_NAME" == push ]] &&
  [[ -n "$(git diff --name-only "$BASE" HEAD -- .release-please-manifest.json)" ]]
then
  release=true
fi
report release "$release"

# A pull request that only raises the version, as release-please's does, is tested on main after the merge.
# Not so on main: a release publishes what was tested there.
version_only=false
if [[ "$GITHUB_EVENT_NAME" == pull_request ]] &&
  lines=$(git diff --unified=0 "$BASE" HEAD -- Directory.Build.props | grep -E '^[-+]' | grep -vE '^(---|\+\+\+) ') &&
  ! grep -qvE '^[-+] *<Version>[0-9.]+</Version> <!-- x-release-please-version -->\s*$' <<< "$lines"
then
  version_only=true
fi

# Code consists only of the source, tests, build tooling, sample fixtures, project configuration,
# and the CI actions, scripts and test workflow listed here. Every other path does not count as code.
code_paths=(
  src
  tests
  build
  THIRD-PARTY-NOTICES.md
  .github/actions
  .github/scripts
  .github/workflows/test.yml
  LogLens.sln
  Directory.Build.targets
  global.json
  dotnet-tools.json
  .editorconfig
)

# A version-only Directory.Build.props change is not code. Otherwise, it configures the build.
if [[ "$version_only" == false ]]; then
  code_paths+=(Directory.Build.props)
fi

if changed "${code_paths[@]}"
then
  report code true
else
  report code false
fi
