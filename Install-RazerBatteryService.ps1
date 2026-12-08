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
    $exeCandidates = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter 'RazerBattery-*.exe' -File -ErrorAction SilentlyContinue)
    $distDirectory = Join-Path $PSScriptRoot 'dist'
    if (Test-Path -LiteralPath $distDirectory) {
        $exeCandidates += @(Get-ChildItem -LiteralPath $distDirectory -Filter 'RazerBattery-*.exe' -File -ErrorAction SilentlyContinue)
    }
    $sourceExe = $exeCandidates |
        ForEach-Object {
            $versionMatch = [regex]::Match($_.BaseName, '^RazerBattery-(\d+(?:\.\d+)+)$')
            if ($versionMatch.Success) {
                try { [pscustomobject]@{ File = $_; Version = [Version]$versionMatch.Groups[1].Value } } catch { }
            }
        } |
        Sort-Object -Property Version -Descending |
        Select-Object -First 1 |
        ForEach-Object { $_.File }
    if (-not $sourceExe) { throw 'В распакованном архиве не найден RazerBattery-*.exe.' }
    Write-Host ('Версия для установки: ' + $sourceExe.Name)
    if (Get-Process -Name 'RazerBattery' -ErrorAction SilentlyContinue) {
        throw 'Сначала закрой Razer Battery в системном трее, затем запусти установку ещё раз.'
    }

    $serviceName = 'RazerBatteryPublisher'
    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($service) {
        if ($service.Status -ne 'Stopped') {
            Stop-Service -Name $serviceName -Force
            (Get-Service -Name $serviceName).WaitForStatus('Stopped', [TimeSpan]::FromSeconds(15))
        }
        $service.Dispose()
        & "$env:SystemRoot\System32\sc.exe" delete $serviceName | Out-Null
        $deleteDeadline = (Get-Date).AddSeconds(15)
        do {
            Start-Sleep -Milliseconds 500
            $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
        } while ($service -and (Get-Date) -lt $deleteDeadline)
        if ($service) {
            throw 'Windows ещё не завершил удаление предыдущей службы. Подожди немного и запусти установку снова.'
        }
    }

    $installDirectory = Join-Path $env:ProgramFiles 'RazerBattery'
    New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
    $installedExe = Join-Path $installDirectory 'RazerBattery.exe'
    Copy-Item -LiteralPath $sourceExe.FullName -Destination $installedExe -Force

    $binaryPath = '"' + $installedExe + '" --service'
    New-Service -Name $serviceName -BinaryPathName $binaryPath -StartupType Automatic -DisplayName 'Razer Battery Settings Publisher' | Out-Null
    Start-Service -Name $serviceName
    (Get-Service -Name $serviceName).WaitForStatus('Running', [TimeSpan]::FromSeconds(15))

    $startMenu = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs'
    $shortcutPath = Join-Path $startMenu 'Razer Battery.lnk'
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $installedExe
    $shortcut.WorkingDirectory = $installDirectory
    $shortcut.Save()

    Write-Host 'Готово. Windows будет показывать заряд Barracuda X рядом с устройством, пока приложение работает в трее.' -ForegroundColor Green
    Write-Host 'Запусти Razer Battery через меню «Пуск» и включи «Запускать вместе с Windows», если хочешь обновлять уровень автоматически после входа.'
}
catch {
    Write-Host ('Ошибка установки: ' + $_.Exception.Message) -ForegroundColor Red
    exit 1
}

Start-Sleep -Seconds 3
