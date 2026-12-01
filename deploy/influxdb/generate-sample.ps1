param(
    [int]$Days = 7,
    [int]$StepMinutes = 10,
    [string]$Measurement = "temperature",
    [string]$Field = "value",
    [string]$Sensor = "greenhouse-1",
    [string]$OutFile = (Join-Path $PSScriptRoot "sample/temperatures.lp")
)

$ErrorActionPreference = "Stop"

New-Item -ItemType Directory -Force -Path (Split-Path $OutFile) | Out-Null

$end = [DateTimeOffset]::UtcNow
$end = [DateTimeOffset]::new($end.Year, $end.Month, $end.Day, $end.Hour, ($end.Minute - ($end.Minute % $StepMinutes)), 0, [TimeSpan]::Zero)
$start = $end.AddDays(-$Days)
$random = [System.Random]::new(42)
$lines = [System.Collections.Generic.List[string]]::new()

for ($t = $start; $t -le $end; $t = $t.AddMinutes($StepMinutes)) {
    $hour = $t.Hour + $t.Minute / 60.0
    $daily = 6.0 * [Math]::Sin(([Math]::PI / 12.0) * ($hour - 9.0))
    $value = [Math]::Round(24.0 + $daily + ($random.NextDouble() - 0.5), 2)
    $nanos = $t.ToUnixTimeSeconds() * 1000000000
    $lines.Add(("{0},sensor={1} {2}={3} {4}" -f $Measurement, $Sensor, $Field, $value.ToString([System.Globalization.CultureInfo]::InvariantCulture), $nanos))
}

# InfluxDB line protocol rejects CRLF, which WriteAllLines emits on Windows.
[System.IO.File]::WriteAllText($OutFile, ($lines -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))
Write-Host "Wrote $($lines.Count) points to $OutFile"
