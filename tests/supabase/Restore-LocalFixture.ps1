param([int]$Port = 55439)
$ErrorActionPreference = 'Stop'
$env:PGOPTIONS = '-c client_min_messages=warning'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$databaseName = 'lgvagas_test_' + [guid]::NewGuid().ToString('N')
$psql = (Get-Command psql.exe -ErrorAction Stop).Source
& $psql -X -q -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U postgres -d postgres -c "DO `$`$ BEGIN IF NOT EXISTS(SELECT 1 FROM pg_roles WHERE rolname='anon') THEN CREATE ROLE anon NOLOGIN; END IF; IF NOT EXISTS(SELECT 1 FROM pg_roles WHERE rolname='authenticated') THEN CREATE ROLE authenticated NOLOGIN; END IF; IF NOT EXISTS(SELECT 1 FROM pg_roles WHERE rolname='service_role') THEN CREATE ROLE service_role NOLOGIN BYPASSRLS; END IF; END `$`$;"
if ($LASTEXITCODE -ne 0) { throw 'Cannot prepare local roles' }
& $psql -X -q -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U postgres -d postgres -c "CREATE DATABASE $databaseName"
if ($LASTEXITCODE -ne 0) { throw 'Cannot create isolated test database' }
$fixture = Join-Path $PSScriptRoot 'fixture.sql'
$migrationFiles = Get-ChildItem -LiteralPath (Join-Path $repoRoot 'supabase/migrations') -Filter '*.sql' | Sort-Object Name
& $psql -X -q -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U postgres -d $databaseName -f $fixture
if ($LASTEXITCODE -ne 0) { throw 'Cannot restore original schema' }
foreach ($migration in $migrationFiles) {
    & $psql -X -q -v ON_ERROR_STOP=1 -h 127.0.0.1 -p $Port -U postgres -d $databaseName -f $migration.FullName
    if ($LASTEXITCODE -ne 0) { throw "Migration failed: $($migration.Name)" }
}
if ($LASTEXITCODE -ne 0) { throw 'Schema restoration or migration failed' }
$env:LGVAGAS_TEST_POSTGRES = "Host=127.0.0.1;Port=$Port;Database=$databaseName;Username=postgres;SSL Mode=Disable"
& dotnet run --project (Join-Path $repoRoot 'tests/LG_Vagas.SupabaseTests/LG_Vagas.SupabaseTests.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL integration checks failed' }
Write-Host "Isolated database retained for inspection: $databaseName"
