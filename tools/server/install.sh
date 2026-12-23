#!/usr/bin/env bash
# Installs or updates the backend on a Debian or Ubuntu server, behind Caddy (automatic https).
# deploy.ps1 uploads this folder's files and runs it as root; running it again is safe.
set -euo pipefail

readonly DOMAIN="${1:?Usage: install.sh <web address, e.g. crippled-toe.duckdns.org>}"
readonly SERVICE=crippled-toe
readonly APP_ROOT=/opt/crippled-toe
readonly CONFIG=/etc/crippled-toe
readonly HEALTH_URL=http://127.0.0.1:5080/health
readonly HEALTH_TRIES=90 # 2 seconds each: the first start downloads Postgres
readonly CADDY_REPO=https://dl.cloudsmith.io/public/caddy/stable

cd "$(dirname "$0")"

step() { printf '\n> %s\n' "$1"; }

[[ $DOMAIN =~ ^[A-Za-z0-9]([A-Za-z0-9.-]*[A-Za-z0-9])?$ ]] || { echo "'$DOMAIN' is not a web address." >&2; exit 1; }

install_packages() {
    export DEBIAN_FRONTEND=noninteractive
    apt-get update -q
    apt-get install -qy ca-certificates curl gnupg systemd-timesyncd tzdata ufw unattended-upgrades \
        "$(apt-cache --names-only search '^libicu[0-9]+$' | cut -d' ' -f1 | sort -V | tail -n1)"

    curl -fsSL "$CADDY_REPO/gpg.key" | gpg --dearmor --yes -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
    curl -fsSL "$CADDY_REPO/debian.deb.txt" -o /etc/apt/sources.list.d/caddy-stable.list
    chmod o+r /usr/share/keyrings/caddy-stable-archive-keyring.gpg /etc/apt/sources.list.d/caddy-stable.list
    apt-get update -q
    apt-get install -qy caddy
}

enable_security_updates() {
    cat > /etc/apt/apt.conf.d/52crippled-toe <<'APT'
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
Unattended-Upgrade::Origins-Pattern:: "site=dl.cloudsmith.io";
Unattended-Upgrade::Automatic-Reboot "true";
Unattended-Upgrade::Automatic-Reboot-Time "04:30";
APT
}

allow_only_ssh_and_web() {
    ufw allow 22/tcp
    ufw allow 80/tcp
    ufw allow 443
    ufw --force enable
}

# Only once a key works, or this would lock everyone out.
turn_off_password_logins() {
    [[ -s /root/.ssh/authorized_keys ]] || return 0
    printf 'PasswordAuthentication no\nKbdInteractiveAuthentication no\nPermitRootLogin prohibit-password\n' \
        > /etc/ssh/sshd_config.d/10-crippled-toe.conf
    sshd -t
    systemctl reload ssh
}

install_settings() {
    id "$SERVICE" &> /dev/null || useradd --system --home-dir /var/lib/crippled-toe --shell /usr/sbin/nologin "$SERVICE"
    install -d -m 750 -o root -g "$SERVICE" "$CONFIG"
    printf 'AllowedHosts="localhost;127.0.0.1;%s"\n' "$DOMAIN" > "$CONFIG/server.env"
    local file
    for file in appsettings.Production.json firebase.json; do
        if [[ -f $file ]]; then install -m 640 -o root -g "$SERVICE" "$file" "$CONFIG/$file"; rm "$file"; fi
    done
    install -m 644 crippled-toe.service /etc/systemd/system/crippled-toe.service
    systemctl daemon-reload
    systemctl enable -q "$SERVICE"
}

wait_until_healthy() {
    local try
    for ((try = 0; try < HEALTH_TRIES; try++)); do
        if curl -fs -o /dev/null "$HEALTH_URL"; then return 0; fi
        sleep 2
    done
    return 1
}

switch_to() {
    ln -sfn "$1" "$APP_ROOT/current"
    systemctl restart "$SERVICE"
    wait_until_healthy
}

install_backend() {
    local release previous
    release="$APP_ROOT/$(date -u +%Y%m%d%H%M%S)"
    previous="$(readlink "$APP_ROOT/current" || true)"
    install -d -m 755 "$APP_ROOT" "$release"
    tar -xzf backend.tar.gz -C "$release" --no-same-owner
    chmod -R u=rwX,go=rX "$release"
    chmod 755 "$release/CrippledToe.Api"
    ln -s "$CONFIG/appsettings.Production.json" "$release/appsettings.Production.json"

    if ! switch_to "$release"; then
        journalctl -u "$SERVICE" -n 40 --no-pager >&2
        if [[ -n $previous ]]; then
            echo 'The new version did not start: going back to the previous one.' >&2
            switch_to "$previous" || true
        fi
        rm -rf "$release"
        exit 1
    fi
    find "$APP_ROOT" -mindepth 1 -maxdepth 1 -type d ! -path "$release" ! -path "${previous:-$release}" -exec rm -rf {} +
}

serve_https() {
    printf '%s {\n\tencode\n\treverse_proxy 127.0.0.1:5080\n}\n' "$DOMAIN" > /etc/caddy/Caddyfile
    systemctl enable -q caddy
    systemctl reload-or-restart caddy
}

if ! command -v caddy > /dev/null; then
    step 'Installing Caddy, the firewall and automatic security updates (a few minutes)'
    install_packages
fi
enable_security_updates
allow_only_ssh_and_web
turn_off_password_logins

step 'Installing the backend'
install_settings
install_backend

step "Serving it on https://$DOMAIN"
serve_https
