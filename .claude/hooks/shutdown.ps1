# Shutdown after a Claude Code task (see README.md next to this file).
#   -Action Schedule -Delay <sec> : (re)register a one-time Task Scheduler task that runs -Action Run.
#   -Action Cancel                : remove the task and abort a shutdown countdown already started.
#   -Action Run [-DryRun]         : close the Claude app (gracefully, then forcibly), then shut the PC down.
#   -Action Status                : print whether the task is registered and when it fires.
# Task Scheduler runs the task outside the Claude process tree, so closing Claude cannot kill it.
param(
    [ValidateSet('Schedule', 'Cancel', 'Run', 'Status')][string]$Action = 'Status',
    [int]$Delay = 60,
    [switch]$DryRun
)

$TaskName = 'PluginsSandbox-ClaudeShutdown'
$LogDir = Join-Path $env:TEMP 'claude-hooks-pluginssandbox'
$LogFile = Join-Path $LogDir 'shutdown.log'

function Write-ShutdownLog([string]$Message) {
    try {
        New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
        Add-Content -Path $LogFile -Value ("{0:yyyy-MM-dd HH:mm:ss} {1}" -f (Get-Date), $Message) -Encoding UTF8
    } catch {}
}

function Get-ClaudeProcesses {
    Get-Process -Name 'claude' -ErrorAction SilentlyContinue
}

switch ($Action) {
    'Schedule' {
        if ($Delay -lt 10) { $Delay = 10 }
        $script = $PSCommandPath
        $argLine = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$script`" -Action Run"
        if ($DryRun) { $argLine += ' -DryRun' }
        $at = (Get-Date).AddSeconds($Delay)
        $taskAction = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $argLine
        $trigger = New-ScheduledTaskTrigger -Once -At $at
        $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable
        Register-ScheduledTask -TaskName $TaskName -Action $taskAction -Trigger $trigger -Settings $settings -Force | Out-Null
        Write-ShutdownLog ("Scheduled at {0:HH:mm:ss} (in {1}s){2}" -f $at, $Delay, $(if ($DryRun) { ' [dry run]' } else { '' }))
        "Scheduled: {0:HH:mm:ss}" -f $at
    }
    'Cancel' {
        $had = $null -ne (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue)
        Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
        & shutdown.exe /a 2>$null | Out-Null
        if ($had) { Write-ShutdownLog 'Cancelled' }
        if ($had) { 'Cancelled' } else { 'Nothing scheduled' }
    }
    'Status' {
        $task = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
        if ($task) {
            $info = $task | Get-ScheduledTaskInfo
            "Scheduled: {0:HH:mm:ss}" -f $info.NextRunTime
        } else { 'Nothing scheduled' }
    }
    'Run' {
        Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
        $procs = @(Get-ClaudeProcesses)
        Write-ShutdownLog ("Run{0}: {1} Claude process(es)" -f $(if ($DryRun) { ' [dry run]' } else { '' }), $procs.Count)
        if ($DryRun) {
            foreach ($p in $procs) { Write-ShutdownLog ("  would close {0} {1}" -f $p.Id, $p.Path) }
            Write-ShutdownLog '  would run: shutdown.exe /s /t 10'
            return
        }

        # 1. Ask the app to close its windows.
        foreach ($p in $procs) {
            try { if ($p.MainWindowHandle -ne [IntPtr]::Zero) { [void]$p.CloseMainWindow() } } catch {}
        }
        $deadline = (Get-Date).AddSeconds(20)
        while ((Get-ClaudeProcesses) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }

        # 2. Whatever is still running (tray, child processes, a "quit?" dialog) is stopped.
        for ($i = 0; $i -lt 3 -and (Get-ClaudeProcesses); $i++) {
            Get-ClaudeProcesses | Stop-Process -Force -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 2
        }
        $left = @(Get-ClaudeProcesses).Count
        Write-ShutdownLog ("Claude processes left: {0}" -f $left)

        # 3. Shut down. No /f: an app with unsaved changes (Unity, Rider) may still hold the shutdown.
        Write-ShutdownLog 'shutdown.exe /s /t 10'
        & shutdown.exe /s /t 10 /c 'Claude Code task finished: shutting down (PluginsSandbox hook).'
    }
}
