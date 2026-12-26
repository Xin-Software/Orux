#!/usr/bin/env bash
# Run after archive verification. Only the distribution package manager needs root.
set -euo pipefail
mode=${1:-ask}
export PATH="$PATH:/usr/sbin:/sbin"
missing=()
check_tools() {
    missing=()
    for tool in bwrap slirp4netns unshare nsenter ip iptables ip6tables iptables-restore ip6tables-restore; do
        command -v "$tool" >/dev/null || missing+=("$tool")
    done
    if ! /usr/bin/python3 -ISB -c 'import sys; sys.exit(sys.version_info < (3, 12))' 2>/dev/null; then
        missing+=("Python 3.12+")
    fi
    [[ -s /etc/ssl/certs/ca-certificates.crt || -s /etc/pki/tls/certs/ca-bundle.crt ]] || missing+=(ca-certificates)
}

check_tools
if ((${#missing[@]})); then
    echo "Missing Linux sandbox requirements: ${missing[*]}" >&2
    packages=(bubblewrap slirp4netns util-linux python3 ca-certificates)
    if [[ -x /usr/bin/apt-get ]]; then
        manager=/usr/bin/apt-get
        packages+=(iptables iproute2)
    elif [[ -x /usr/bin/dnf ]]; then
        manager=/usr/bin/dnf
        packages+=(iptables-nft iproute)
    else
        echo "Install these requirements with your system package manager before using networked tools." >&2
        [[ $mode != install ]]
        exit
    fi
    if [[ $mode == ask ]]; then
        if [[ ! -t 2 ]] || ! read -r -p "Install sandbox packages with $manager now? [Y/n] " answer </dev/tty ||
            [[ ! $answer =~ ^([Yy]([Ee][Ss])?)?$ ]]; then
            echo "Run orux update --install-dependencies to enable sandbox setup later." >&2
            exit 0
        fi
    fi
    elevate=()
    if ((EUID != 0)); then
        [[ -x /usr/bin/sudo ]] || { echo "Package installation requires sudo." >&2; exit 1; }
        elevate=(/usr/bin/sudo)
    fi
    if [[ $manager == /usr/bin/apt-get ]]; then
        "${elevate[@]}" "$manager" update
    fi
    "${elevate[@]}" "$manager" install -y "${packages[@]}"
    check_tools
    if ((${#missing[@]})); then
        echo "The distribution still lacks: ${missing[*]}. Check the supported Linux versions." >&2
        exit 1
    fi
fi
if ((EUID != 0)) && ! unshare --user --map-current-user --net true 2>/dev/null; then
    echo "WARNING: Host policy blocks network namespaces. Ask an administrator to check user namespaces and AppArmor." >&2
fi
