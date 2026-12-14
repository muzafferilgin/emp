# EMP Logo Bridge - Windows Gorev Zamanlayici Kurulumu (5 Dakikada Bir)
param(
    [string]$PythonExe = "python",
    [string]$WorkDir = $PSScriptRoot,
    [int]$IntervalMinutes = 5
)

$TaskName = "EMP_Logo_Bridge_Sync"
$ScriptPath = Join-Path $WorkDir "logo_bridge.py"
$ConfigPath = Join-Path $WorkDir "config.json"

if (-not (Test-Path $ConfigPath)) {
    Write-Error "config.json bulunamadi! Once config.example.json dosyasini config.json olarak kopyalayip doldurun."
    exit 1
}

$Action = New-ScheduledTaskAction -Execute $PythonExe -Argument "`"$ScriptPath`" --config `"$ConfigPath`" --mode all" -WorkingDirectory $WorkDir
$Trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes $IntervalMinutes) -RepetitionDuration ([TimeSpan]::MaxValue)
$Settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Minutes 4)

Register-ScheduledTask -TaskName $TaskName -Action $Action -Trigger $Trigger -Settings $Settings -Force | Out-Null
Write-Host "Kurulum tamamlandi: '$TaskName' her $IntervalMinutes dakikada bir otomatik calisacak." -ForegroundColor Green
