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
