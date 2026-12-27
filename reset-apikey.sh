
#!/usr/bin/env bash
set -euo pipefail

# Distroboxes running Strata.
STRATA_BOXES=(
    sr1
    sr2
    st3
)

# Distrobox containing the SBX environments.
SBX_HOST=sn2

# SBX environments receiving the API key.
SBX_ENVS=(
    opencode2-prompts
    opencode2-blender
    opencode2-spacevors
    opencode2-pubr
)

# Read API key without echoing it.
read -rsp "Enter Strata API key: " STRATA_API_KEY
echo

[[ -n "$STRATA_API_KEY" ]] || {
    echo "Error: API key cannot be empty" >&2
    exit 1
}

# Generate safely shell-quoted export statement.
printf -v export_line 'export STRATA_API_KEY=%q' "$STRATA_API_KEY"
unset STRATA_API_KEY

# Update each Strata distrobox.
for box in "${STRATA_BOXES[@]}"; do
    echo "Updating Strata container $box..."

    printf '%s\n' "$export_line" |
      distrobox enter --name "$box" --no-tty -- bash -c '
        set -e
        umask 077

        cat > "$HOME/.strata-api-key.sh"

        grep -qxF '\''source "$HOME/.strata-api-key.sh"'\'' "$HOME/.bashrc" ||
          printf "%s\n" '\''source "$HOME/.strata-api-key.sh"'\'' >> "$HOME/.bashrc"

        chmod 600 "$HOME/.strata-api-key.sh"
      '

    echo "Updated $box."
done

# Update SBX environments through the designated host.
for sandbox in "${SBX_ENVS[@]}"; do
    echo "Updating SBX environment $sandbox..."

    printf '%s\n' "$export_line" |
      distrobox enter --name "$SBX_HOST" --no-tty -- \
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
echo "Strata API key successfully distributed."
echo "Distroboxes: ${STRATA_BOXES[*]}"
echo "SBX environments: ${SBX_ENVS[*]}"
echo "Restart Strata and OpenCode processes to apply the new key."
