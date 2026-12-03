#!/usr/bin/env bash
# Sets up the Riftstorm game host: service user, folders, deploy script and service.
# Run as root. Safe to run again. nginx and the certificate are not touched; the
# site block is maintained by hand (see docs/DISTRIBUTION.md).
set -euo pipefail

ROOT=/opt/riftstorm
SERVICE=riftstorm-server
SOURCE_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

fail() {
    echo "ERROR: $*" >&2
    exit 1
}

[ "$(id -u)" -eq 0 ] || fail "Run as root."
for tool in python3 systemctl; do
    command -v "${tool}" >/dev/null || fail "'${tool}' is not installed."
done

echo "== Service user and folders"
id -u riftstorm >/dev/null 2>&1 || useradd --system --home-dir /var/lib/riftstorm --shell /usr/sbin/nologin riftstorm
install -d -m 755 "${ROOT}" "${ROOT}/releases"
# Holds server.env (account service key), which is written by hand and never by this script.
install -d -m 700 /etc/riftstorm

echo "== Deploy script and service"
install -m 755 "${SOURCE_DIR}/riftstorm_deploy.py" /usr/local/bin/riftstorm-deploy
install -m 644 "${SOURCE_DIR}/${SERVICE}.service" "/etc/systemd/system/${SERVICE}.service"
systemctl daemon-reload
# Enabled for boot; the first deployment starts it.
systemctl enable "${SERVICE}.service"

echo "Host is ready. Publish a release, then run: riftstorm-deploy"
