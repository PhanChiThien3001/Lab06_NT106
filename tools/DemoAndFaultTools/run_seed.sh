#!/usr/bin/env bash
# Reset+seed inventory_test. Mật khẩu lấy từ biến môi trường PGPASSWORD (không commit).
# Usage: PGPASSWORD=... ./run_seed.sh <host> <stock> ["Ten goc"]
set -euo pipefail
psql -h "${1:?host}" -U "${PGUSER:-qa_test}" -d inventory_test -v stock="${2:-50}" -v name="${3:-But bi}" -f "$(dirname "$0")/sql/seed_reset_test.sql"
