# Chạy: $env:INV_SERVER_HOST="..."; $env:INV_SERVER_PORT="5000"; $env:INV_TEST_DB="Host=..;Database=inventory_test;Username=qa_test;Password=..."
dotnet test .\Inventory.UnitTests --logger "trx;LogFileName=unit.trx" --results-directory ..\evidence\automated
dotnet test .\Inventory.IntegrationTests --logger "trx;LogFileName=integration.trx" --results-directory ..\evidence\automated
# Test bị Skip trong .trx = BLOCKED (không tính PASS).
