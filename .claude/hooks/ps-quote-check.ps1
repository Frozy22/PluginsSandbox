# Parses a Windows PowerShell 5.1 command (read from a UTF-8 file) and reports:
#   parseErrors - the command would not run at all;
#   quoteIssues - an argument of a native program contains a bare double quote,
#                 which Windows PowerShell 5.1 drops when it builds the command line;
#   emptyArgs   - an empty string argument of a native program, which 5.1 drops.
# Output: one JSON object on stdout. Any internal failure prints {} (the hook then allows the call).
param([Parameter(Mandatory = $true)][string]$Path)

$ErrorActionPreference = 'Stop'
try {
    $code = [System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8)
    $tokens = $null
    $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseInput($code, [ref]$tokens, [ref]$errors)

    $parseErrors = @()
    foreach ($e in $errors) {
        $parseErrors += [ordered]@{
            line    = $e.Extent.StartLineNumber
            column  = $e.Extent.StartColumnNumber
            message = $e.Message
        }
    }

    $quoteIssues = @()
    $emptyArgs = @()
    # Programs that parse their raw command line with their own rules.
    $ownQuoting = @('cmd', 'msiexec', 'explorer', 'rundll32', 'wsl', 'wscript', 'cscript')

    if ($parseErrors.Count -eq 0) {
        $commands = $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] }, $true)
        $cache = @{}
        foreach ($c in $commands) {
            $name = $c.GetCommandName()
            if (-not $name) { continue }
            if ($c.Extent.Text -match '(^|\s)--%(\s|$)') { continue }

            if (-not $cache.ContainsKey($name)) {
                $info = Get-Command -Name $name -ErrorAction SilentlyContinue | Select-Object -First 1
                $native = $false
                if ($info) { $native = ($info.CommandType -eq 'Application') }
                elseif ($name -match '\.(exe|com)$') { $native = $true }
                $cache[$name] = $native
            }
            if (-not $cache[$name]) { continue }

            $leaf = [System.IO.Path]::GetFileNameWithoutExtension($name).ToLowerInvariant()
            if ($ownQuoting -contains $leaf) { continue }

            foreach ($el in ($c.CommandElements | Select-Object -Skip 1)) {
                $value = $null
                if ($el -is [System.Management.Automation.Language.StringConstantExpressionAst]) { $value = $el.Value }
                elseif ($el -is [System.Management.Automation.Language.ExpandableStringExpressionAst]) { $value = $el.Value }
                else { continue }

                $text = $el.Extent.Text
                if ($text.Length -gt 120) { $text = $text.Substring(0, 117) + '...' }
                if ($value -eq '') {
                    $emptyArgs += [ordered]@{ program = $leaf; line = $el.Extent.StartLineNumber; arg = $text }
                }
                elseif ($value -match '(?<!\\)"') {
                    $quoteIssues += [ordered]@{ program = $leaf; line = $el.Extent.StartLineNumber; arg = $text }
                }
            }
        }
    }

    [ordered]@{ parseErrors = $parseErrors; quoteIssues = $quoteIssues; emptyArgs = $emptyArgs } |
        ConvertTo-Json -Depth 4 -Compress
}
catch {
    '{}'
}
