#!/usr/bin/env bash
set -Eeuo pipefail
trap 'status=$?; echo "Deployment script failed at line $LINENO (exit $status)" >&2; exit "$status"' ERR
umask 077

image=${1:?Usage: deploy.sh repository@sha256:digest}
[[ "$image" =~ ^[a-z0-9./_-]+@sha256:[a-f0-9]{64}$ ]] || {
    echo 'Invalid deployment image: expected repository@sha256:digest.' >&2
    exit 2
}
release_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
cd /opt/learnable

# Serialize manual deployments as well as Actions deployments.
exec 9>.deploy.lock
flock -w 180 9
test -s .env || { echo 'Missing /opt/learnable/.env' >&2; exit 1; }
test -s "$release_dir/docker-compose.yml"
docker compose version >/dev/null

previous_id=$(docker inspect --format '{{.Image}}' learnable-api 2>/dev/null || true)
if [[ -n "$previous_id" && ! -s docker-compose.yml ]]; then
    echo 'Copy the currently deployed Compose file to /opt/learnable/docker-compose.yml first.' >&2
    exit 1
fi
rollback_image="learnable-api-rollback:$(basename "$release_dir")"
if [[ -n "$previous_id" ]]; then
    docker image tag "$previous_id" "$rollback_image"
fi

compose=(docker compose --project-name learnable --project-directory /opt/learnable --env-file /opt/learnable/.env)
# Validate without printing resolved environment values. Pull failure leaves the API untouched.
API_IMAGE="$image" "${compose[@]}" -f "$release_dir/docker-compose.yml" config --quiet
docker pull "$image"

if API_IMAGE="$image" "${compose[@]}" -f "$release_dir/docker-compose.yml" up -d --wait --wait-timeout 120 api; then
    install -m 600 "$release_dir/docker-compose.yml" docker-compose.yml
    printf 'API_IMAGE=%s\n' "$image" > .deployed-image.env
    echo "Deployment healthy: $image"
else
    echo 'Deployment failed its container health check.' >&2
    if [[ -n "$previous_id" ]]; then
        echo 'Restoring previous image and Compose configuration.' >&2
        if API_IMAGE="$rollback_image" "${compose[@]}" -f docker-compose.yml up -d --wait --wait-timeout 120 api; then
            printf 'API_IMAGE=%s\n' "$rollback_image" > .deployed-image.env
            echo 'Rollback healthy.' >&2
        else
            echo 'Rollback failed; inspect the container on the server.' >&2
        fi
    else
        echo 'No previous API image exists for rollback.' >&2
    fi
    exit 1
fi
