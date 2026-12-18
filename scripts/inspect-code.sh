#!/usr/bin/env bash
# JetBrains inspection of the whole solution, run before every commit. Exit code 1 when there is anything to fix.
#   scripts/inspect-code.sh             # builds first
#   scripts/inspect-code.sh --no-build  # right after a build
# Needs jq and: dotnet tool install --global JetBrains.ReSharper.GlobalTools
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

# Public code nothing uses yet. Listed, but not a failure: the modules are still being written, and the contracts
# they will use come first. Remove this list when they are complete.
NOT_USED_YET='["UnusedMember.Global","UnusedType.Global","UnusedParameter.Global","UnusedMemberInSuper.Global","NotAccessedPositionalProperty.Global","ClassNeverInstantiated.Global"]'

for tool in jb jq; do
    command -v "$tool" >/dev/null 2>&1 || { echo "$tool not found - the inspection did not run." >&2; exit 2; }
done

[[ "${1:-}" == "--no-build" ]] || dotnet build SoftHouse.slnx -v quiet

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
if ! jb inspectcode SoftHouse.slnx --no-build --severity=SUGGESTION --format=Sarif --output="$work/report.sarif" >"$work/log" 2>&1; then
    tail -20 "$work/log" >&2
    echo "The inspection failed to run." >&2
    exit 2
fi

list() {
    jq -r --argjson later "$NOT_USED_YET" --argjson want "$1" '
        .runs[].results[]?
        | select((.ruleId as $rule | $later | index($rule) != null) == $want)
        | .locations[0].physicalLocation as $at
        | "\($at.artifactLocation.uri):\($at.region.startLine // 0)  \(.ruleId)  \(.message.text)"' "$work/report.sarif" | sort
}

later="$(list true)"
fix="$(list false)"
if [[ -n "$later" ]]; then
    echo "Not used yet ($(wc -l <<<"$later")), for information:"
    echo "$later"
    echo ""
fi
if [[ -n "$fix" ]]; then
    echo "To fix ($(wc -l <<<"$fix")):"
    echo "$fix"
    exit 1
fi
echo "Inspection: nothing to fix."
