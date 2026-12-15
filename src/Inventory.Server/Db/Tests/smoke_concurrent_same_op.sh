#!/usr/bin/env bash
# DB-level concurrency smoke test. Run after migrations 001-003 and dev_seed.sql.
# All 5 requests use the same OperationId AND the same canonical SHA-256 payload.
set -euo pipefail
DB="${1:?Usage: ./smoke_concurrent_same_op.sh <database>}"
HERE="$(cd "$(dirname "$0")" && pwd)"
P=(psql -qAt -v ON_ERROR_STOP=1 -d "$DB")
CLIENT="cccccccc-0000-4000-8000-00000000000c"
"${P[@]}" -c "CREATE EXTENSION IF NOT EXISTS pgcrypto"
"${P[@]}" -c "INSERT INTO client_device (client_id, branch_id) SELECT '$CLIENT', branch_id FROM branch WHERE branch_code='BR-A' ON CONFLICT (client_id) DO NOTHING"
BEFORE=$("${P[@]}" -c "SELECT stock_qty FROM product WHERE sku='SKU-100'")
if command -v uuidgen >/dev/null 2>&1; then OP="$(uuidgen | tr '[:upper:]' '[:lower:]')"; elif [ -r /proc/sys/kernel/random/uuid ]; then OP="$(cat /proc/sys/kernel/random/uuid)"; else OP="c0000000-0000-4000-8000-$(printf '%012d' "$RANDOM")"; fi
TMP_OUT=$(mktemp)
trap 'rm -f "$TMP_OUT"' EXIT

for i in 1 2 3 4 5; do
  (
    "${P[@]}" -f "$HERE/emulate_apply_sale.sql" \
      -c "BEGIN; SELECT '${i}:' || pg_temp.apply_sale('$OP','SKU-100',5,(SELECT branch_id FROM branch WHERE branch_code='BR-A'),'$CLIENT','CONC'); SELECT pg_sleep(1); COMMIT;"
  ) 2>&1 | grep -E '^[1-5]:' >> "$TMP_OUT" &
done
wait
AFTER=$("${P[@]}" -c "SELECT stock_qty FROM product WHERE sku='SKU-100'")
DOCS=$("${P[@]}" -c "SELECT count(*) FROM document WHERE operation_id='$OP'")
APPLIED_CNT=$(grep -c ':APPLIED$' "$TMP_OUT" || true)
DUP_CNT=$(grep -c ':DUPLICATE$' "$TMP_OUT" || true)

echo "stock_before=$BEFORE stock_after=$AFTER docs=$DOCS applied=$APPLIED_CNT duplicate=$DUP_CNT"
[ "$((BEFORE-AFTER))" -eq 5 ] && [ "$DOCS" -eq 1 ] && [ "$APPLIED_CNT" -eq 1 ] && [ "$DUP_CNT" -eq 4 ] && echo "CONCURRENT SAME PAYLOAD PASS" || { echo "CONCURRENT SAME PAYLOAD FAIL"; cat "$TMP_OUT"; exit 1; }
