#!/usr/bin/env bash
# Sends a packed version to the server, whose command for the key deploys it: send.sh <version.tar.gz>
# DEPLOY_HOST is the server's address; DEPLOY_KEY, the private key; and DEPLOY_KNOWN_HOSTS, the server's own key. It fails if the
# server says that the site does not work.
set -euo pipefail
for name in DEPLOY_HOST DEPLOY_KEY DEPLOY_KNOWN_HOSTS; do
  if [[ -z "${!name:-}" ]]; then
    echo "$name is empty. A secret of an environment is empty in a job that does not name the environment." >&2
    exit 2
  fi
done

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
install -m 600 /dev/null "$work/key"
echo "$DEPLOY_KEY" > "$work/key"
echo "$DEPLOY_KNOWN_HOSTS" > "$work/known_hosts"
ssh -i "$work/key" -o IdentitiesOnly=yes -o BatchMode=yes -o ServerAliveInterval=30 -o StrictHostKeyChecking=yes \
  -o HostKeyAlias=server -o UserKnownHostsFile="$work/known_hosts" "deploy@$DEPLOY_HOST" < "$1"
