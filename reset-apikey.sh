#!/usr/bin/env bash
set -euo pipefail

# Distroboxes running Strata.
STRATA_BOXES=(
    sr1
    sr2
    st3
)

# Distroboxes running native Pyroclast.
PYROCLAST_BOXES=(
    pyro
)

# Distrobox containing the SBX environments.
SBX_HOST=sn2

# SBX environments receiving the Strata API key.
SBX_ENVS=(
    opencode2-prompts
    opencode2-blender
    opencode2-spacevors
    opencode2-pubr
)

# Read API key without echoing it.
read -rsp "Enter API key: " API_KEY
echo

[[ -n "$API_KEY" ]] || {
    echo "Error: API key cannot be empty" >&2
    exit 1
}

# Generate safely shell-quoted export statements.
printf -v STRATA_EXPORT 'export STRATA_API_KEY=%q' "$API_KEY"
printf -v PYROCLAST_EXPORT 'export PYROCLAST_API_KEY=%q' "$API_KEY"
unset API_KEY

# Update Strata distroboxes.
for box in "${STRATA_BOXES[@]}"; do
    echo "Updating Strata container $box..."

    printf '%s\n' "$STRATA_EXPORT" |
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

# Update native Pyroclast distroboxes.
for box in "${PYROCLAST_BOXES[@]}"; do
    echo "Updating Pyroclast container $box..."

    printf '%s\n' "$PYROCLAST_EXPORT" |
      distrobox enter --name "$box" --no-tty -- bash -c '
        set -e
        umask 077

        cat > "$HOME/.pyroclast-api-key.sh"

        grep -qxF '\''source "$HOME/.pyroclast-api-key.sh"'\'' "$HOME/.bashrc" ||
          printf "%s\n" '\''source "$HOME/.pyroclast-api-key.sh"'\'' >> "$HOME/.bashrc"

        chmod 600 "$HOME/.pyroclast-api-key.sh"
      '

    echo "Updated $box."
done

# Update SBX environments through the designated host.
for sandbox in "${SBX_ENVS[@]}"; do
    echo "Updating SBX environment $sandbox..."

    printf '%s\n' "$STRATA_EXPORT" |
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

unset STRATA_EXPORT PYROCLAST_EXPORT

echo
echo "API key distribution successful."
echo "Strata distroboxes: ${STRATA_BOXES[*]:-(none)}"
echo "Pyroclast distroboxes: ${PYROCLAST_BOXES[*]:-(none)}"
echo "SBX environments: ${SBX_ENVS[*]:-(none)}"
echo
echo "Restart Strata, Pyroclast and OpenCode processes to apply the new key."