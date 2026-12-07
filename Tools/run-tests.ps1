param(
    [string[]]$Tests = @(),
    [int]$TimeoutSec = 180
)
# Runs Marble Rush play mode tests one at a time with a hard wall-clock timeout,
# so a hung test is killed instead of blocking the whole run.
$unity = "C:\Unity\6000.6.12f1\Editor\Unity.exe"
$project = Split-Path $PSScriptRoot -Parent
$out = Join-Path $project "Logs\test-out"
New-Item -ItemType Directory -Force $out | Out-Null

foreach ($t in $Tests) {
    $name = $t.Split('.')[-1]
    $xml = Join-Path $out "$name.xml"
    $log = Join-Path $out "$name.log"
    Remove-Item $xml, $log -ErrorAction SilentlyContinue
    Remove-Item "$project\Temp\UnityLockfile" -ErrorAction SilentlyContinue
    $args = @('-batchmode', '-nographics', '-projectPath', $project, '-runTests', '-testPlatform', 'PlayMode',
        '-testFilter', $t, '-testResults', $xml, '-logFile', $log, '-stackTraceLogType', 'None')
    $p = Start-Process -FilePath $unity -ArgumentList $args -PassThru
    if (-not $p.WaitForExit($TimeoutSec * 1000)) {
        Get-CimInstance Win32_Process | Where-Object { $_.ParentProcessId -eq $p.Id } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
        Start-Sleep 2
        "{0,-42} TIMEOUT (killed after {1}s)" -f $name, $TimeoutSec
    }
    elseif (Test-Path $xml) {
        [xml]$x = Get-Content $xml
        foreach ($c in $x.SelectNodes("//test-case")) {
            "{0,-42} {1}" -f $c.name, $c.result
            if ($c.result -ne 'Passed') { "    " + ($c.failure.message.InnerText -replace "\s+", " ") }
        }
    }
    else { "{0,-42} NO RESULT (exit {1})" -f $name, $p.ExitCode }
    Select-String -Path $log -Pattern '^\[(result|info|scan)\]|error CS' -ErrorAction SilentlyContinue | ForEach-Object { "    " + $_.Line.Trim() }
}
