# Creates or deletes generated test data for Case 1 through the running API. Both databases get the same data.
#
#   .\slucaj1.ps1 Create -Size Small      50 students,        20 places
#   .\slucaj1.ps1 Create -Size Medium     5 000 students,     500 places
#   .\slucaj1.ps1 Create -Size Large      2 000 000 students, 5 000 places
#   .\slucaj1.ps1 Create -Students 100000 -Places 1000
#   .\slucaj1.ps1 Delete
#
# Delete removes only generated records. Your own students and places stay.
param(
    [Parameter(Mandatory)][ValidateSet('Create', 'Delete')][string]$Action,
    [ValidateSet('Small', 'Medium', 'Large')][string]$Size = 'Small',
    [int]$Students,
    [int]$Places,
    [ValidateSet('sql', 'mongo')][string[]]$Database = @('sql', 'mongo'),
    [string]$BaseUrl = 'http://localhost:5258'
)

$ErrorActionPreference = 'Stop'

$sizes = @{
    Small  = @{ brojStudenata = 50; brojMesta = 20 }
    Medium = @{ brojStudenata = 5000; brojMesta = 500 }
    Large  = @{ brojStudenata = 2000000; brojMesta = 5000 }
}

$request = $sizes[$Size]
if ($Students) { $request.brojStudenata = $Students }
if ($Places) { $request.brojMesta = $Places }

foreach ($name in $Database) {
    $url = "$BaseUrl/api/$name/slucaj1/podaci"
    try {
        if ($Action -eq 'Create') {
            $result = Invoke-RestMethod -Method Post -Uri $url -TimeoutSec 0 `
                -ContentType 'application/json' -Body ($request | ConvertTo-Json)
        }
        else {
            $result = Invoke-RestMethod -Method Delete -Uri $url -TimeoutSec 0
        }
    }
    catch {
        # The API explains the reason in the response body. Windows PowerShell may leave ErrorDetails empty,
        # and then the body has to be read from the response itself.
        $reason = $_.Exception.Message
        $body = $_.ErrorDetails.Message
        if (-not $body -and $_.Exception.Response -is [System.Net.HttpWebResponse]) {
            $stream = $_.Exception.Response.GetResponseStream()
            if ($stream.CanSeek) { $stream.Position = 0 }
            $body = (New-Object System.IO.StreamReader($stream)).ReadToEnd()
        }
        if ($body) {
            try {
                $problem = $body | ConvertFrom-Json
                if ($problem.errors) { $reason = $problem.errors | ConvertTo-Json -Compress }
                elseif ($problem.detail) { $reason = $problem.detail }
                elseif ($problem.title) { $reason = $problem.title }
            }
            catch { }
        }
        Write-Host "${name}: $reason" -ForegroundColor Red
        exit 1
    }

    $verb = if ($Action -eq 'Create') { 'created' } else { 'deleted' }
    '{0,-5} {1} {2:N0} students and {3:N0} places in {4:N1} s' -f `
        $name, $verb, $result.brojStudenata, $result.brojMesta, ($result.trajanjeMs / 1000)
}
