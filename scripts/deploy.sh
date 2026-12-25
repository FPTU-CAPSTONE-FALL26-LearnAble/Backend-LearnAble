#!/usr/bin/env bash
set -Eeuo pipefail
umask 077

root=/home/ubuntu/apps/learnable/Backend-LearnAble
release_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
image=${1:?Usage: deploy.sh repository@sha256:digest source-commit-sha}
source_sha=${2:?Usage: deploy.sh repository@sha256:digest source-commit-sha}

[[ "$release_dir" == "$root"/.deploy/releases/* ]] || {
    echo 'Release files must be staged inside the production checkout.' >&2
    exit 2
}
[[ "$image" =~ ^[a-z0-9./_-]+@sha256:[a-f0-9]{64}$ ]] || {
    echo 'Image must be pinned to a registry digest.' >&2
    exit 2
}
[[ "$source_sha" =~ ^[a-f0-9]{40}$ ]] || {
    echo 'Source commit SHA is invalid.' >&2
    exit 2
}
test -d "$root/.git"
test -s "$root/.env"
test -s "$release_dir/source.bundle"
test -s "$release_dir/docker-compose.rabbitmq.yml"
test -s "$release_dir/docker-compose.face.yml"
docker compose version >/dev/null

exec 9>"$root/.deploy.lock"
flock -w 180 9
git -C "$root" diff --quiet || { echo 'Tracked checkout changes need review.' >&2; exit 1; }
git -C "$root" diff --cached --quiet || { echo 'Staged checkout changes need review.' >&2; exit 1; }
grep -qx 'DB_NAME=learnable' "$root/.env" || { echo 'Expected DB_NAME=learnable.' >&2; exit 1; }

previous_sha=$(git -C "$root" rev-parse HEAD)
previous_id=$(docker inspect --format '{{.Image}}' learnable-api 2>/dev/null || true)
cp -- "$root/docker-compose.yml" "$release_dir/previous-compose.yml"
if test -f "$root/docker-compose.rabbitmq.yml" &&
   docker inspect --format '{{range .Config.Env}}{{println .}}{{end}}' learnable-api 2>/dev/null |
       grep -x 'AccountImports__Messaging__Provider=RabbitMq' >/dev/null; then
    cp -- "$root/docker-compose.rabbitmq.yml" "$release_dir/previous-compose.rabbitmq.yml"
fi
cp -- "$root/.env" "$release_dir/previous.env"
if test -f "$root/docker-compose.face.yml" &&
   [[ -n "$(docker inspect --format '{{range .Mounts}}{{if eq .Destination "/app/face-models"}}{{.Source}}{{end}}{{end}}' learnable-api 2>/dev/null || true)" ]]; then
    cp -- "$root/docker-compose.face.yml" "$release_dir/previous-compose.face.yml"
fi
if test -f "$root/.deployed-image.env"; then
    cp -- "$root/.deployed-image.env" "$release_dir/previous-image.env"
fi
if test -f "$root/.deployed-commit.env"; then
    cp -- "$root/.deployed-commit.env" "$release_dir/previous-commit.env"
fi
rollback_image="learnable-api-rollback:$(basename "$release_dir")"
compose=(docker compose --project-name learnable --project-directory "$root" --env-file "$root/.env" -f "$root/docker-compose.yml" -f "$root/docker-compose.rabbitmq.yml")
source_changed=false
container_changed=false

on_error() {
    status=$?
    trap - ERR
    echo "Deployment failed at line $BASH_LINENO (exit $status)." >&2
    cp -- "$release_dir/previous.env" "$root/.env" || true
    if test -f "$release_dir/previous-image.env"; then
        cp -- "$release_dir/previous-image.env" "$root/.deployed-image.env" || true
    else
        rm -f -- "$root/.deployed-image.env"
    fi
    if test -f "$release_dir/previous-commit.env"; then
        cp -- "$release_dir/previous-commit.env" "$root/.deployed-commit.env" || true
    else
        rm -f -- "$root/.deployed-commit.env"
    fi
    if [[ "$source_changed" == true ]]; then
        git -C "$root" checkout --detach "$previous_sha" || echo 'Source checkout needs manual review.' >&2
    fi
    if [[ "$container_changed" == true && -n "$previous_id" ]]; then
        echo 'Restoring the container that was running before this deployment.' >&2
        docker image tag "$previous_id" "$rollback_image" || true
        rollback_compose=(docker compose --project-name learnable --project-directory "$root" --env-file "$root/.env" -f "$release_dir/previous-compose.yml")
        if test -f "$release_dir/previous-compose.rabbitmq.yml"; then
            rollback_compose+=(-f "$release_dir/previous-compose.rabbitmq.yml")
        fi
        if test -f "$release_dir/previous-compose.face.yml"; then
            rollback_compose+=(-f "$release_dir/previous-compose.face.yml")
        fi
        if API_IMAGE="$rollback_image" "${rollback_compose[@]}" up -d --wait --wait-timeout 120 api; then
            echo 'Previous container restored.' >&2
        else
            echo 'Automatic container restore failed; inspect EC2 immediately.' >&2
        fi
    fi
    exit "$status"
}
trap on_error ERR

echo 'Stage: load the exact source commit from the CI bundle'
git -C "$root" fetch "$release_dir/source.bundle" HEAD
git -C "$root" cat-file -e "$source_sha^{commit}"
source_changed=true
git -C "$root" checkout --detach "$source_sha"
cmp -s "$root/docker-compose.yml" "$release_dir/docker-compose.yml" || {
    echo 'Staged Compose file differs from the fetched source commit.' >&2
    false
}
cmp -s "$root/docker-compose.rabbitmq.yml" "$release_dir/docker-compose.rabbitmq.yml" || {
    echo 'Staged RabbitMQ Compose file differs from the fetched source commit.' >&2
    false
}
cmp -s "$root/docker-compose.face.yml" "$release_dir/docker-compose.face.yml" || {
    echo 'Staged face Compose file differs from the fetched source commit.' >&2
    false
}
# Optional until models are provisioned. Retain an existing mount across subsequent releases.
if grep -Eq '^FACE_MODELS_PATH=.+$' "$root/.env"; then
    compose+=(-f "$root/docker-compose.face.yml")
elif test -f "$release_dir/previous-compose.face.yml"; then
    echo 'Retain FACE_MODELS_PATH to preserve the existing face model mount.' >&2
    false
fi

echo 'Stage: validate the image, Compose configuration and key volume'
API_IMAGE="$image" "${compose[@]}" config --quiet
# Read all Compose output. grep -q can close the pipe after the first match,
# making Compose fail with a broken pipe under pipefail (observed as exit 255).
API_IMAGE="$image" "${compose[@]}" config --volumes | grep -x credential-keys >/dev/null
docker volume inspect learnable_credential-keys >/dev/null
docker pull "$image"

echo 'Stage: start the verified image'
container_changed=true
API_IMAGE="$image" "${compose[@]}" up -d --wait --wait-timeout 120 api
[[ "$(docker inspect --format '{{.Config.Image}}' learnable-api)" == "$image" ]]
for provider_key in AccountImports__Messaging__Provider Judge0__Messaging__Provider ResultReleaseMessaging__Provider; do
    docker exec learnable-api printenv "$provider_key" | grep -x RabbitMq >/dev/null
done
docker inspect --format '{{range .Mounts}}{{if eq .Destination "/app/keys"}}{{.Name}}{{end}}{{end}}' learnable-api | grep -x learnable_credential-keys >/dev/null
docker exec learnable-api printenv DB_NAME | grep -x learnable >/dev/null
curl -fsS -o /dev/null http://127.0.0.1:8080/health
[[ "$(curl -sS -o /dev/null -w '%{http_code}' http://127.0.0.1:8080/api/v1/me/notifications/unread-count)" == 401 ]]
[[ "$(curl -sS -o /dev/null -w '%{http_code}' http://127.0.0.1:8080/api/v1/me/practice-sessions)" == 401 ]]

echo 'Stage: record the approved release for future restarts'
image_file=$(mktemp "$root/.deployed-image.env.XXXXXX")
printf 'API_IMAGE=%s\n' "$image" > "$image_file"
chmod 600 "$image_file"
mv -f -- "$image_file" "$root/.deployed-image.env"
commit_file=$(mktemp "$root/.deployed-commit.env.XXXXXX")
printf 'SOURCE_COMMIT=%s\n' "$source_sha" > "$commit_file"
chmod 600 "$commit_file"
mv -f -- "$commit_file" "$root/.deployed-commit.env"

# A manually invoked Compose command must fail without the pinned release file.
if grep -q '^API_IMAGE=' "$root/.env"; then
    env_file=$(mktemp "$root/.env.XXXXXX")
    grep -v '^API_IMAGE=' "$root/.env" > "$env_file"
    chmod 600 "$env_file"
    mv -f -- "$env_file" "$root/.env"
fi

trap - ERR
echo "Deployment healthy: commit $source_sha, image $image"
