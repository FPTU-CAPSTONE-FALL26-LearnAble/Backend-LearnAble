#!/usr/bin/env bash
set -Eeuo pipefail

root=/home/ubuntu/apps/learnable/Backend-LearnAble
release_file="$root/.deployed-image.env"
test -s "$root/.env" || { echo 'Production .env is missing.' >&2; exit 1; }
test -s "$release_file" || { echo 'Pinned release file is missing.' >&2; exit 1; }

image=$(sed -n 's/^API_IMAGE=//p' "$release_file" | tail -n 1)
[[ "$image" =~ ^[a-z0-9./_-]+@sha256:[a-f0-9]{64}$ ]] || {
    echo 'Pinned release image is invalid.' >&2
    exit 1
}

case "${1:-}" in
    down|rm)
        echo 'Use a reviewed maintenance procedure to remove production containers.' >&2
        exit 2
        ;;
    up|restart|start|stop|pull)
        exec 9>"$root/.deploy.lock"
        flock -w 180 9
        ;;
esac

cd "$root"
compose_files=(-f "$root/docker-compose.yml")
if test -f "$root/docker-compose.rabbitmq.yml"; then
    compose_files+=(-f "$root/docker-compose.rabbitmq.yml")
fi
if grep -Eq '^FACE_MODELS_PATH=.+$' "$root/.env"; then
    test -s "$root/docker-compose.face.yml"
    compose_files+=(-f "$root/docker-compose.face.yml")
elif [[ -n "$(docker inspect --format '{{range .Mounts}}{{if eq .Destination "/app/face-models"}}{{.Source}}{{end}}{{end}}' learnable-api 2>/dev/null || true)" ]]; then
    echo 'Retain FACE_MODELS_PATH to preserve the existing face model mount.' >&2
    exit 1
fi
env -u API_IMAGE docker compose --project-name learnable \
    --project-directory "$root" \
    --env-file "$root/.env" --env-file "$release_file" \
    "${compose_files[@]}" "$@"
