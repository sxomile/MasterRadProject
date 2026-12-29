# Creates the application database and runs the six DDL scripts in order.
# Stops without changing anything if the database already exists.
param(
    [string]$Server = '.\SQLEXPRESS',
    [string]$Database = 'MasterRadDb'
)

$ErrorActionPreference = 'Stop'

# UTF-8 collation: VARCHAR columns keep Serbian Latin and Cyrillic letters without changing the DDL.
$collation = 'Latin1_General_100_CI_AS_SC_UTF8'

if ($Database -notmatch '^\w+$') { throw "Invalid database name '$Database'." }

$exists = sqlcmd -S $Server -E -b -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = N'$Database';"
if ($LASTEXITCODE -ne 0) { throw "Cannot connect to $Server." }
if (("$exists").Trim() -ne '0') { throw "Database $Database already exists on $Server. Nothing was changed." }

sqlcmd -S $Server -E -b -Q "CREATE DATABASE [$Database] COLLATE $collation;"
if ($LASTEXITCODE -ne 0) { throw "Creating $Database failed." }

# Name order matters: Slucaj2 references the Mesto table from Slucaj1.
Get-ChildItem -Path $PSScriptRoot -Filter 'Slucaj*.sql' | Sort-Object Name | ForEach-Object {
    Write-Host "Running $($_.Name)"
    sqlcmd -S $Server -E -b -I -d $Database -i $_.FullName
    if ($LASTEXITCODE -ne 0) { throw "$($_.Name) failed." }
}

Write-Host "$Database is ready on $Server."
