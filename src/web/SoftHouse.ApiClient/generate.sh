#!/usr/bin/env bash
# Regenerates the C# clients (Kiota) from the OpenAPI documents in openapi/. The documents are kept in git, so a change
# of the API shows up in review next to the change of the client.
#   ./generate.sh                                  from the documents in git
#   ./generate.sh --fetch [http://localhost:5113]  from a running gateway: refreshes the documents first
# Needs jq and curl for --fetch.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"

if [[ "${1:-}" == "--fetch" ]]; then
    gateway="${2:-http://localhost:5113}"
    for name in sales operations gateway; do
        # Through a variable: a failed download must not leave an empty document behind.
        document="$(curl -fsS --max-time 30 "$gateway/openapi/$name.json" | jq -f normalize.jq)"
        printf '%s\n' "$document" > "openapi/$name.json"
    done
    echo "Documents refreshed from $gateway"
fi

dotnet tool restore > /dev/null
for client in sales:Sales operations:Operations gateway:Gateway; do
    name="${client#*:}"
    dotnet kiota generate \
        --language csharp \
        --openapi "openapi/${client%:*}.json" \
        --class-name "${name}Client" \
        --namespace-name "SoftHouse.ApiClient.$name" \
        --output "Generated/$name" \
        --exclude-backward-compatible \
        --clean-output \
        --log-level Error
done
