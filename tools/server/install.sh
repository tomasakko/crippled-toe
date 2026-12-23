#!/usr/bin/env bash
# Installs or updates the backend on a Debian, Ubuntu or Raspberry Pi OS machine with https in front: Caddy on a server
# with its own web address, Tailscale (only your own devices get in) on a machine at home.
# deploy.ps1 uploads this folder's files and runs it as root; running it again is safe.
set -euo pipefail

readonly TARGET="${1:?Usage: install.sh <web address, e.g. crippled-toe.duckdns.org> | --tailscale}"
readonly SERVICE=crippled-toe
readonly APP_ROOT=/opt/crippled-toe
readonly CONFIG=/etc/crippled-toe
readonly BACKEND=127.0.0.1:5080
readonly HEALTH_URL="http://$BACKEND/health"
readonly HEALTH_TRIES=90 # 2 seconds each: the first start downloads Postgres
readonly CADDY_REPO=https://dl.cloudsmith.io/public/caddy/stable
readonly TAILSCALE_REPO=https://pkgs.tailscale.com/stable

cd "$(dirname "$0")"

step() { printf '\n> %s\n' "$1"; }

fail() { echo "$1" >&2; exit 1; }

# A freshly started machine may still be updating itself.
apt_install() { apt-get -o DPkg::Lock::Timeout=300 install -qy "$@"; }

install_packages() {
    export DEBIAN_FRONTEND=noninteractive
    apt-get update -q
    apt_install ca-certificates curl gnupg systemd-timesyncd tzdata ufw unattended-upgrades \
        "$(apt-cache --names-only search '^libicu[0-9]+$' | cut -d' ' -f1 | sort -V | tail -n1)"
}

install_caddy() {
    curl -fsSL "$CADDY_REPO/gpg.key" | gpg --dearmor --yes -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
    curl -fsSL "$CADDY_REPO/debian.deb.txt" -o /etc/apt/sources.list.d/caddy-stable.list
    chmod o+r /usr/share/keyrings/caddy-stable-archive-keyring.gpg /etc/apt/sources.list.d/caddy-stable.list
    apt-get update -q
    apt_install caddy
}

install_tailscale() {
    local system
    system="$(. /etc/os-release && echo "$ID/$VERSION_CODENAME")"
    curl -fsSL "$TAILSCALE_REPO/$system.noarmor.gpg" -o /usr/share/keyrings/tailscale-archive-keyring.gpg
    curl -fsSL "$TAILSCALE_REPO/$system.tailscale-keyring.list" -o /etc/apt/sources.list.d/tailscale.list
    chmod o+r /usr/share/keyrings/tailscale-archive-keyring.gpg /etc/apt/sources.list.d/tailscale.list
    apt-get update -q
    apt_install tailscale
}

enable_security_updates() {
    cat > /etc/apt/apt.conf.d/52crippled-toe <<'APT'
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
Unattended-Upgrade::Origins-Pattern:: "site=dl.cloudsmith.io";
Unattended-Upgrade::Origins-Pattern:: "site=pkgs.tailscale.com";
Unattended-Upgrade::Origins-Pattern:: "site=archive.raspberrypi.com";
Unattended-Upgrade::Automatic-Reboot "true";
Unattended-Upgrade::Automatic-Reboot-Time "04:30";
APT
}

# The other arguments are ufw rules for the way in besides SSH.
allow_only_ssh_and() {
    local rule
    ufw allow 22/tcp
    for rule in "$@"; do
        # shellcheck disable=SC2086 # a rule is several words
        ufw allow $rule
    done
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

join_tailscale() {
    # The Pi's own DNS stays as it is, so the backend keeps working when Tailscale is down.
    tailscale status &> /dev/null || tailscale up --accept-dns=false
    DOMAIN="$(tailscale status --json --peers=false | grep -Po '"DNSName": *"\K[^"]+(?=\.")' | head -n1 || true)"
    [[ -n $DOMAIN ]] || fail 'Tailscale gave this machine no name. Turn on MagicDNS at https://login.tailscale.com/admin/dns and try again.'
}

install_settings() {
    id "$SERVICE" &> /dev/null || useradd --system --home-dir /var/lib/crippled-toe --shell /usr/sbin/nologin "$SERVICE"
    install -d -m 750 -o root -g "$SERVICE" "$CONFIG"
    printf 'AllowedHosts="localhost;127.0.0.1;%s"\n' "$DOMAIN" > "$CONFIG/server.env"
    echo "$DOMAIN" > "$CONFIG/web-address"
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

# No "encode": the backend compresses the app's files itself and leaves API answers alone on purpose (WebApp.cs).
serve_with_caddy() {
    printf '%s {\n\treverse_proxy %s\n}\n' "$DOMAIN" "$BACKEND" > /etc/caddy/Caddyfile
    systemctl enable -q caddy
    systemctl reload-or-restart caddy
}

# Left alone once it is set up, so a choice for Funnel (public) survives an update.
serve_with_tailscale() {
    [[ $(tailscale serve status) == *"$BACKEND"* ]] || tailscale serve --bg "http://$BACKEND"
}

if [[ $TARGET == --tailscale ]]; then
    proxy=tailscale
    ways_in=('in on tailscale0')
elif [[ $TARGET =~ ^[A-Za-z0-9]([A-Za-z0-9.-]*[A-Za-z0-9])?$ ]]; then
    proxy=caddy
    ways_in=(80/tcp 443)
    DOMAIN="$TARGET"
else
    fail "'$TARGET' is not a web address."
fi

if ! command -v "$proxy" > /dev/null; then
    step "Installing ${proxy^}, the firewall and automatic security updates (a few minutes)"
    install_packages
    "install_$proxy"
fi
enable_security_updates
allow_only_ssh_and "${ways_in[@]}"
turn_off_password_logins

if [[ $proxy == tailscale ]]; then
    step 'Connecting to Tailscale (when a link shows, open it on your PC and sign in)'
    join_tailscale
fi

step 'Installing the backend'
install_settings
install_backend

step "Serving it on https://$DOMAIN"
"serve_with_$proxy"
