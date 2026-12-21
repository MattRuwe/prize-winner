# shellcheck shell=bash
# A production copy for tools/env.sh up --data prod-copy. Sourced, never run.
#
# The order is the safety: production's database is exported (read-only), then imported and
# scrubbed in a throwaway SQL Server container on THIS machine, verified, and exported again. Only
# the scrubbed copy goes to the cloud. The unscrubbed rows never exist anywhere but production and
# a local container that is deleted however this ends.
#
#   1. tools/backup-prod.sh --export        production -> a local .bacpac (Entra sign-in, read-only)
#   2. a local container imports it, then runs tools/sql/scrub-credentials.sql and
#      tools/env/scrub-contacts.sql; each fails unless its count of what's left is 0
#   3. sqlpackage exports the scrubbed database
#   4. the environment's SQL firewall opens to this machine, sqlpackage imports the scrubbed copy
#      into the environment's (empty) database, and the rule is removed
#
# Only after step 4 does `up` tag the group `scrubbed`; deploy refuses a production copy without it.

PROD_COPY_CONTAINER=""
PROD_COPY_RULE=""
PROD_COPY_SERVER=""

prod_copy_checks() {
    in_workflow && die "a production copy reads production; it runs from your own login only."
    need_tools docker python3
    docker info > /dev/null 2>&1 || die "Docker isn't running; a production copy is scrubbed in a local container."
    docker image inspect "$SQL_IMAGE" > /dev/null 2>&1 || die "pull $SQL_IMAGE first (local dev already uses it)."
    SQLPACKAGE="$(command -v sqlpackage 2>/dev/null || echo "$HOME/.dotnet/tools/sqlpackage")"
    [[ -x "$SQLPACKAGE" ]] || die "sqlpackage isn't installed: dotnet tool install -g microsoft.sqlpackage"
}

# However the script ends (the EXIT trap in env.sh runs this): the local container and every bacpac
# go, and the firewall rule is removed.
copy_cleanup() {
    [[ -n "$PROD_COPY_CONTAINER" ]] && docker rm -f "$PROD_COPY_CONTAINER" > /dev/null 2>&1
    rm -f "$PRIVATE_DIR"/*.bacpac
    if [[ -n "$PROD_COPY_RULE" ]]; then
        az_ sql server firewall-rule delete --resource-group "$(env_group "$PROD_COPY_NAME")" --server "$PROD_COPY_SERVER" \
            --name "$PROD_COPY_RULE" > /dev/null 2>&1 || warn "couldn't remove firewall rule $PROD_COPY_RULE; remove it by hand."
    fi
    PROD_COPY_CONTAINER=""; PROD_COPY_RULE=""
}

# copy_database <name> <environment password> <environment SQL server name> <its FQDN>
copy_database() {
    PROD_COPY_NAME="$1"
    local password="$2" server="$3" fqdn="$4"
    local cache="${XDG_CACHE_HOME:-$HOME/.cache}/templateapp/prod.bacpac"

    say "  exporting production (tools/backup-prod.sh --export)..."
    "$TOOLS/backup-prod.sh" --export > "$PRIVATE_DIR/export.log" 2>&1 \
        || { cat "$PRIVATE_DIR/export.log" >&2; die "the export failed. If it was the firewall: tools/backup-prod.sh --export --open-firewall, then up again."; }
    mv "$cache" "$PRIVATE_DIR/prod.bacpac"

    say "  importing into a throwaway local SQL Server..."
    local sa; sa="$(generate_password 24)"
    PROD_COPY_CONTAINER="templateapp-prodcopy-$PROD_COPY_NAME"
    docker rm -f "$PROD_COPY_CONTAINER" > /dev/null 2>&1 || true
    docker run -d --name "$PROD_COPY_CONTAINER" -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=$sa" \
        -p 127.0.0.1::1433 "$SQL_IMAGE" > /dev/null
    local port attempt
    port="$(docker port "$PROD_COPY_CONTAINER" 1433/tcp | head -1 | sed 's/.*://')"
    sqlcmd_local() { docker exec -i -e "SQLCMDPASSWORD=$sa" "$PROD_COPY_CONTAINER" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -I -b "$@"; }
    for _ in $(seq 1 30); do sqlcmd_local -Q "SELECT 1" > /dev/null 2>&1 && break; sleep 2; done
    "$SQLPACKAGE" /Action:Import /SourceFile:"$PRIVATE_DIR/prod.bacpac" /TargetServerName:"localhost,$port" \
        /TargetDatabaseName:Copy /TargetUser:sa /TargetPassword:"$sa" /TargetTrustServerCertificate:True > "$PRIVATE_DIR/import.log" 2>&1 \
        || { tail -5 "$PRIVATE_DIR/import.log" >&2; die "the local import failed."; }
    rm -f "$PRIVATE_DIR/prod.bacpac"

    say "  scrubbing..."
    sqlcmd_local -d Copy -h -1 -W -i /dev/stdin < "$TOOLS/sql/scrub-credentials.sql" \
        || die "the credential scrub failed. Nothing left this machine."
    local hash; hash="$(printf '%s' "$password" | python3 -I "$ENV_HERE/identity-hash.py")"
    [[ "$hash" =~ ^[A-Za-z0-9+/]+=*$ ]] || die "the password hash isn't base64."
    { printf "DECLARE @AdminPasswordHash nvarchar(max) = N'%s';\n" "$hash"; cat "$ENV_HERE/scrub-contacts.sql"; } \
        | sqlcmd_local -d Copy -h -1 -W -i /dev/stdin \
        || die "the contact scrub failed. Nothing left this machine."

    say "  exporting the scrubbed copy..."
    "$SQLPACKAGE" /Action:Export /SourceServerName:"localhost,$port" /SourceDatabaseName:Copy \
        /SourceUser:sa /SourcePassword:"$sa" /SourceTrustServerCertificate:True \
        /TargetFile:"$PRIVATE_DIR/scrubbed.bacpac" > "$PRIVATE_DIR/export2.log" 2>&1 \
        || { tail -5 "$PRIVATE_DIR/export2.log" >&2; die "exporting the scrubbed copy failed."; }
    docker rm -f "$PROD_COPY_CONTAINER" > /dev/null 2>&1; PROD_COPY_CONTAINER=""

    say "  importing into the environment's database..."
    local ip; ip="$(curl -s --max-time 10 https://api.ipify.org || true)"
    [[ "$ip" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]] || die "couldn't determine this machine's public IP."
    PROD_COPY_SERVER="$server"; PROD_COPY_RULE="prod-copy-import"
    az_ sql server firewall-rule create --resource-group "$(env_group "$PROD_COPY_NAME")" --server "$server" \
        --name "$PROD_COPY_RULE" --start-ip-address "$ip" --end-ip-address "$ip" > /dev/null
    # Your membership in the SQL admin group can take a few minutes to reach Azure SQL.
    local imported=false
    for attempt in 1 2 3 4 5 6; do
        if "$SQLPACKAGE" /Action:Import /SourceFile:"$PRIVATE_DIR/scrubbed.bacpac" /TargetServerName:"$fqdn" \
                /TargetDatabaseName:"$AZURE_SQL_DATABASE" /AccessToken:"$(sql_access_token)" > "$PRIVATE_DIR/import2.log" 2>&1; then
            imported=true; break
        fi
        warn "  the import was refused (sign-in still propagating?); trying again in a minute."
        sleep 60
    done
    [[ "$imported" == true ]] || { tail -5 "$PRIVATE_DIR/import2.log" >&2; die "importing into the environment failed. down, then up."; }
    copy_cleanup
}
