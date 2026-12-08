$ErrorActionPreference = 'Stop'

$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $scriptPath = $PSCommandPath
    $arguments = '-NoProfile -ExecutionPolicy Bypass -File "' + $scriptPath + '"'
    $process = Start-Process -FilePath "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -ArgumentList $arguments -Verb RunAs -PassThru -Wait
    exit $process.ExitCode
}

try {
    $runningApp = Get-Process -Name 'RazerBattery' -ErrorAction SilentlyContinue
    if ($runningApp) { throw 'Сначала закрой Razer Battery в системном трее, затем запусти удаление ещё раз.' }

    $serviceName = 'RazerBatteryPublisher'
    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($service) {
        if ($service.Status -ne 'Stopped') {
            Stop-Service -Name $serviceName -Force
            (Get-Service -Name $serviceName).WaitForStatus('Stopped', [TimeSpan]::FromSeconds(15))
        }
        & "$env:SystemRoot\System32\sc.exe" delete $serviceName | Out-Null
        Start-Sleep -Seconds 2
    }

    $installDirectory = Join-Path $env:ProgramFiles 'RazerBattery'
    if (Test-Path -LiteralPath $installDirectory) {
        $expectedDirectory = [IO.Path]::GetFullPath((Join-Path $env:ProgramFiles 'RazerBattery'))
        $resolvedDirectory = [IO.Path]::GetFullPath($installDirectory)
        if ($resolvedDirectory -ne $expectedDirectory -or $resolvedDirectory -eq [IO.Path]::GetFullPath($env:ProgramFiles)) {
            throw 'Путь установки не совпадает с ожидаемой папкой Program Files.'
        }
        Remove-Item -LiteralPath $installDirectory -Recurse -Force
    }
    $shortcutPath = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Razer Battery.lnk'
    Remove-Item -LiteralPath $shortcutPath -Force -ErrorAction SilentlyContinue
    Write-Host 'Служба и установленная копия удалены. Распакованный архив и история приложения не затронуты.' -ForegroundColor Green
}
catch {
    Write-Host ('Ошибка удаления: ' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}

Start-Sleep -Seconds 3
