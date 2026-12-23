#!/usr/bin/env bash
# Prints the head commit of the merged pull request behind a push to main, when CI passed on it; else nothing.
# Usage: GH_TOKEN=... find-tested-commit.sh <owner/repo> <pushed commit>
set -euo pipefail

readonly repository="$1" pushed="$2"

read -r number head < <(gh api "repos/$repository/commits/$pushed/pulls" \
  --jq 'map(select(.merged_at)) | first | select(.) | "\(.number) \(.head.sha)"') || exit 0

passed_runs=$(gh api "repos/$repository/actions/workflows/ci.yml/runs?head_sha=$head&event=pull_request&status=success" \
  --jq '.total_count')
if ((passed_runs > 0)); then
  git fetch --quiet origin "refs/pull/$number/head"
  echo "$head"
fi
