#!/usr/bin/env bash
set -Eeuo pipefail

script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
deploy_script="$script_dir/../deploy.sh"
volume_check=$(sed -n '/^API_IMAGE=.*config --volumes |/p' "$deploy_script")
test -n "$volume_check"

# Execute the actual validation command with a mock producer, never Docker or SSH.
# Separate writes reproduce the reader exiting while Compose is still producing output.
mock_compose() {
    case "$scenario" in
        early)
            printf 'credential-keys\n'
            sleep 0.05
            printf 'rabbitmq-data\n'
            ;;
        late) printf 'rabbitmq-data\ncredential-keys\n' ;;
        missing) printf 'rabbitmq-data\n' ;;
        near-match) printf 'other-credential-keys\ncredential-keys-backup\n' ;;
        producer-error)
            printf 'credential-keys\n'
            return 255
            ;;
    esac
}

run_check() (
    set -Eeuo pipefail
    scenario=$1
    image=test-image
    compose=(mock_compose)
    eval "$volume_check"
)

run_check early
run_check late
if run_check missing; then echo 'Missing key volume was accepted.' >&2; exit 1; fi
if run_check near-match; then echo 'A different key volume was accepted.' >&2; exit 1; fi
if run_check producer-error; then echo 'Compose failure was hidden.' >&2; exit 1; fi
echo 'Deployment volume checks passed (5 cases).'
