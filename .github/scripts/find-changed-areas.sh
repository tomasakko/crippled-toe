#!/usr/bin/env bash
# Prints which CI jobs a run needs, as GitHub job outputs ("app=true"). Needs a full checkout.
# Usage: find-changed-areas.sh <base commit> [<commit a pull request already tested>]
set -euo pipefail

readonly base="$1" tested="${2:-}"
readonly ci_files=(.github/workflows/ci.yml .github/scripts)

is_same_as() {
  local commit="$1"
  shift
  # An unknown commit (first push, rewritten history) counts as different, so the job runs.
  git cat-file -e "$commit^{commit}" 2>/dev/null && git diff --quiet "$commit" HEAD -- "$@" "${ci_files[@]}"
}

report_area() {
  local area="$1" is_needed=true
  shift
  if is_same_as "$base" "$@"; then
    is_needed=false
  elif [[ -n "$tested" ]] && is_same_as "$tested" "$@"; then
    is_needed=false
  fi
  echo "$area=$is_needed"
}

report_area app app
# Dart code is covered by the app job; only these can break the Android build itself.
report_area android app/android app/packages app/pubspec.yaml app/pubspec.lock
report_area backend backend
