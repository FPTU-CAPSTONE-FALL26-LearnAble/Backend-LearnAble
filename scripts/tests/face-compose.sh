#!/usr/bin/env bash
set -Eeuo pipefail

script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
test_root=$(mktemp -d "$script_dir/tmp.face-compose.XXXXXX")
[[ "$(realpath "$test_root")" == "$script_dir"/tmp.face-compose.* ]] || exit 2
trap 'rm -rf -- "$test_root"' EXIT
mkdir "$test_root/bin"
export FACE_TEST_DOCKER_LOG="$test_root/docker-arguments"
export PATH="$test_root/bin:$PATH"
cat > "$test_root/bin/docker" <<'MOCK'
#!/usr/bin/env bash
if [[ "$1" == inspect ]]; then
    printf '%s' "${FACE_TEST_HAS_MOUNT:-}"
else
    printf '%s\n' "$@" > "$FACE_TEST_DOCKER_LOG"
fi
MOCK
chmod +x "$test_root/bin/docker"
sed "s|^root=.*|root='$test_root'|" "$script_dir/../compose-prod.sh" > "$test_root/compose-prod.sh"
printf 'API_IMAGE=example/api@sha256:%064d\n' 0 > "$test_root/.deployed-image.env"
printf 'services: {}\n' > "$test_root/docker-compose.yml"
printf 'services: {}\n' > "$test_root/docker-compose.rabbitmq.yml"
printf 'services: {}\n' > "$test_root/docker-compose.face.yml"

printf '# Models not configured\n' > "$test_root/.env"
bash "$test_root/compose-prod.sh" config --quiet
grep -Fx "$test_root/docker-compose.rabbitmq.yml" "$FACE_TEST_DOCKER_LOG" >/dev/null
if grep -Fx "$test_root/docker-compose.face.yml" "$FACE_TEST_DOCKER_LOG" >/dev/null; then exit 1; fi

printf 'FACE_MODELS_PATH=/approved-models\n' > "$test_root/.env"
bash "$test_root/compose-prod.sh" config --quiet
grep -Fx "$test_root/docker-compose.face.yml" "$FACE_TEST_DOCKER_LOG" >/dev/null

printf '# Missing previous mount configuration\n' > "$test_root/.env"
export FACE_TEST_HAS_MOUNT=/approved-models
if bash "$test_root/compose-prod.sh" config --quiet 2>/dev/null; then
    echo 'An existing model mount was silently discarded.' >&2; exit 1
fi
echo 'Production Compose face checks passed (3 cases; no Docker/SSH calls).'
