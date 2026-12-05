#!/usr/bin/env bash
set -euo pipefail

# Read API key without echoing it.
read -rsp "Enter Strata API key: " STRATA_API_KEY
echo

[[ -n "$STRATA_API_KEY" ]] || {
    echo "Error: API key cannot be empty" >&2
    exit 1
}

# Generate safely shell-quoted export statement.
printf -v export_line 'export STRATA_API_KEY=%q' "$STRATA_API_KEY"

# Clear the shell variable when no longer needed.
unset STRATA_API_KEY

echo "Updating sr1..."

# Install into the sr1 distrobox.
printf '%s\n' "$export_line" |
  distrobox enter --name sr1 --no-tty -- bash -c '
    set -e
    umask 077
    cat > "$HOME/.strata-api-key.sh"

    grep -qxF '\''source "$HOME/.strata-api-key.sh"'\'' "$HOME/.bashrc" ||
      printf "%s\n" '\''source "$HOME/.strata-api-key.sh"'\'' >> "$HOME/.bashrc"

    chmod 600 "$HOME/.strata-api-key.sh"
  '

echo "Updated sr1."

# Install into the three SBX environments through sn2.
for sandbox in \
  opencode2-prompts \
  opencode2-blender \
  opencode2-spacevors
do
    echo "Updating $sandbox..."

    printf '%s\n' "$export_line" |
      distrobox enter --name sn2 --no-tty -- \
        sbx exec -i -u root "$sandbox" bash -c '
          set -e
          umask 077

          cat > /etc/strata-api-key.sh

          touch /etc/sandbox-persistent.sh

          grep -qxF ". /etc/strata-api-key.sh" /etc/sandbox-persistent.sh ||
            printf "%s\n" ". /etc/strata-api-key.sh" >> /etc/sandbox-persistent.sh

          chown 1000:1000 /etc/strata-api-key.sh
          chmod 600 /etc/strata-api-key.sh
          chmod 600 /etc/sandbox-persistent.sh
        '

    echo "Updated $sandbox."
done

unset export_line

echo
echo "Strata API key successfully distributed to all environments."
echo "Restart Strata and OpenCode processes to apply the new key."
