#!/usr/bin/env bash
set -euo pipefail
export DEBIAN_FRONTEND=noninteractive
umask 077

# Ubuntu 24.04 provides Docker and Compose v2 through its package repositories.
apt-get -o Acquire::Retries=5 update
apt-get -o Acquire::Retries=5 -o DPkg::Lock::Timeout=300 install -y docker.io docker-compose-v2 util-linux
systemctl enable --now docker
usermod -aG docker ubuntu
install -d -m 700 -o ubuntu -g ubuntu /home/ubuntu/apps/learnable

# Bound Docker logs without changing the application's configuration.
install -d -m 755 /etc/docker
cat > /etc/docker/daemon.json <<'EOF'
{
  "log-driver": "local",
  "log-opts": { "max-size": "10m", "max-file": "3" }
}
EOF
systemctl restart docker
# Canonical AWS Ubuntu images normally include SSM Agent as a snap.
if ! snap list amazon-ssm-agent >/dev/null 2>&1; then
    snap install amazon-ssm-agent --classic
fi
snap start --enable amazon-ssm-agent
docker compose version
touch /home/ubuntu/apps/learnable/.bootstrap-complete
chown ubuntu:ubuntu /home/ubuntu/apps/learnable/.bootstrap-complete
