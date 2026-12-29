# Loads sample-data.json into SQL Server and MongoDB through the running API, so both get the same data
# and the same checks. Stops without changing anything if either database already contains data.
param(
    [string]$BaseUrl = 'http://localhost:5258'
)

$ErrorActionPreference = 'Stop'

# In insert order. Children are sent to /{collection}/{key}/{children} after all their parents exist.
$collections = @(
    @{ Name = 'mesta' }
    @{ Name = 'studenti' }
    @{ Name = 'proizvodjaci'; Key = 'proizvodjacId'; Children = 'sedista' }
    @{ Name = 'nastavnici'; Key = 'maticniBroj'; Children = 'plate' }
    @{ Name = 'dobavljaci' }
    @{ Name = 'zaposleni' }
    @{ Name = 'proizvodi'; Key = 'sifra'; Children = 'stavke' }
)
$databases = 'sql', 'mongo'

function Add-Record([string]$Url, $Record) {
    # Sent as bytes, because Windows PowerShell would not encode Serbian letters as UTF-8 by itself.
    $body = [Text.Encoding]::UTF8.GetBytes(($Record | ConvertTo-Json -Compress))
    Invoke-RestMethod -Method Post -Uri $Url -ContentType 'application/json; charset=utf-8' -Body $body
}

$data = Get-Content -Raw -Encoding UTF8 (Join-Path $PSScriptRoot 'sample-data.json') | ConvertFrom-Json

foreach ($database in $databases) {
    foreach ($collection in $collections) {
        $url = "$BaseUrl/api/$database/$($collection.Name)"
        $response = (Invoke-WebRequest -UseBasicParsing -Uri $url).Content
        if ($response -ne '[]') {
            throw "$database already contains data in $($collection.Name). Nothing was changed."
        }
    }
}

foreach ($database in $databases) {
    foreach ($collection in $collections) {
        $url = "$BaseUrl/api/$database/$($collection.Name)"
        $added = foreach ($record in $data.($collection.Name)) {
            $created = Add-Record $url ($record | Select-Object * -ExcludeProperty sedista, plate, stavke)
            [pscustomobject]@{ Record = $record; Created = $created }
        }

        $childCount = 0
        if ($collection.Children) {
            foreach ($item in $added) {
                foreach ($child in $item.Record.($collection.Children)) {
                    Add-Record "$url/$($item.Created.($collection.Key))/$($collection.Children)" $child | Out-Null
                    $childCount++
                }
            }
        }

        $summary = "${database}: $(@($added).Count) $($collection.Name)"
        if ($collection.Children) { $summary += ", $childCount $($collection.Children)" }
        Write-Host $summary
    }
}

Write-Host 'Sample data loaded into both databases.'
