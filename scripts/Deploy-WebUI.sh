#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."
export COMPOSE_PROJECT_NAME="${COMPOSE_PROJECT_NAME:-universal-tv-controller-webui}"
export TVREMOTE_PORT="${TVREMOTE_PORT:-5101}"

check() {
  if [[ ${#TVREMOTE_ACCESS_TOKEN} -lt 32 || "$TVREMOTE_ACCESS_TOKEN" == replace-* || -z "${TVREMOTE_ACCESS_TOKEN//[[:space:]]/}" ]]; then
    echo '::error::Set WebUI secret TVREMOTE_ACCESS_TOKEN to a random key of at least 32 characters.'
    return 1
  fi
  if [[ ! "$TVREMOTE_PORT" =~ ^[0-9]{1,5}$ ]] || (( 10#$TVREMOTE_PORT < 1024 || 10#$TVREMOTE_PORT > 65535 )); then
    echo '::error::WebUI TVREMOTE_PORT must be between 1024 and 65535.'
    return 1
  fi
  command -v curl >/dev/null
  docker info >/dev/null
  if [[ "$(docker info --format '{{.OSType}}')" != linux ]]; then
    echo '::error::WebUI requires a Linux Docker daemon for host networking.'
    return 1
  fi
  docker compose version
  docker compose -f compose.yaml -f compose.webui.yaml config --quiet
}

# Unset secrets should produce an actionable error, not an unbound-variable error.
export TVREMOTE_ACCESS_TOKEN="${TVREMOTE_ACCESS_TOKEN:-}"

case "${1:-deploy}" in
  check) check; exit ;;
  deploy) check ;;
  *) echo 'Usage: Deploy-WebUI.sh [check|deploy]' >&2; exit 2 ;;
esac

compose=(docker compose -f compose.yaml -f compose.webui.yaml)

# Resolve mutable manual tags to an immutable digest before replacing the service.
# Pull failure leaves the current container running. Never down/prune shared Docker.
docker pull "$TVREMOTE_IMAGE"
TVREMOTE_IMAGE="$(docker image inspect "$TVREMOTE_IMAGE" --format '{{index .RepoDigests 0}}')"
export TVREMOTE_IMAGE
"${compose[@]}" up -d --no-build --pull never tvremote

container_id="$("${compose[@]}" ps -q tvremote)"
for _ in {1..30}; do
  if [[ -n "$container_id" ]] &&
     [[ "$(docker inspect --format '{{.State.Status}}' "$container_id")" == running ]] &&
     curl --fail --silent --max-time 3 "http://127.0.0.1:$TVREMOTE_PORT/healthz" >/dev/null; then
    "${compose[@]}" ps
    if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
      {
        echo '### WebUI deployed'
        echo
        printf -- '- Image: %s\n' "$TVREMOTE_IMAGE"
        printf -- '- LAN port: %s\n' "$TVREMOTE_PORT"
        echo '- Health check: passed'
        echo '- Pairing data: persistent Docker volume (preserved on redeploy)'
      } >> "$GITHUB_STEP_SUMMARY"
    fi
    exit 0
  fi
  sleep 2
done

# Do not dump application logs: startup logs contain a one-time browser login code.
echo '::error::WebUI did not become healthy. Check service logs locally on think-center.'
"${compose[@]}" ps -a
exit 1
