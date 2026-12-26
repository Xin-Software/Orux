#!/usr/bin/env bash
set -euo pipefail

sudo apt-get update -qq
sudo apt-get install -y bubblewrap slirp4netns apparmor-profiles

# Noble ships the Bubblewrap user-namespace policy as an optional profile.
profile=/etc/apparmor.d/bwrap-userns-restrict
if [[ ! -f $profile ]]; then
    sudo install -m 0644 "/usr/share/apparmor/extra-profiles/${profile##*/}" "$profile"
fi
sudo apparmor_parser -r "$profile"

# Networked MXC starts its namespace with util-linux before launching bwrap.
# Scope this exception to the helper on the disposable Ubuntu runner.
if ! unshare --user --map-current-user --net true; then
    sudo apparmor_parser -r <<'PROFILE'
abi <abi/4.0>,
include <tunables/global>

profile orux-ci-unshare /usr/bin/unshare flags=(unconfined) {
    userns,
}
PROFILE
    unshare --user --map-current-user --net true
fi
