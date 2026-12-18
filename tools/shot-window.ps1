# Запускає «Шпаргалку» з тестовими даними (без --tray, тож відкриваються налаштування) і знімає вікно налаштувань.
param(
    [Parameter(Mandatory)] [string]$Out,
    [string]$Exe = "",
    [string]$Data = '',
    [int]$WaitMs = 2500,
    [switch]$Keep,
    [double]$ScrollPercent = -1
)
$ErrorActionPreference = "Stop"
if (-not $Exe) { $Exe = Join-Path $PSScriptRoot "..\src\Shpargalka\bin\Debug\net10.0-windows\Shpargalka.exe" }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Path "$PSScriptRoot\SmokeNative.cs"
if (-not $Data) {
    $Data = Join-Path $env:TEMP ("shpg-shot-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force (Join-Path $Data 'images') | Out-Null
    foreach ($n in 1, 2) {
        $bmp = New-Object System.Drawing.Bitmap 600, 400
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.Clear($(if ($n -eq 1) { [System.Drawing.Color]::Gold } else { [System.Drawing.Color]::LightGreen }))
        $g.DrawString("ТЕСТ $n", (New-Object System.Drawing.Font 'Segoe UI', 64, ([System.Drawing.FontStyle]::Bold)), [System.Drawing.Brushes]::Black, 40, 130)
        $g.Dispose(); $bmp.Save((Join-Path $Data "images\p$n.png"), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    }
    $id = [guid]::NewGuid().ToString()
    $cfg = '{"Version":1,"Autostart":false,"Sheets":[{"Id":"' + $id + '","Name":"Claude Code","Pages":[{"ImageFile":"p1.png","Crop":null},{"ImageFile":"p2.png","Crop":null}],"Bindings":[{"Combo":"Alt+Q","Mode":"Hold"},{"Combo":"F9","Mode":"Toggle"}],"Rule":{"TitleContains":null,"ProcessName":"claude"},"Placement":{"MonitorDevice":null,"X":0.6,"Y":0.05,"W":0.38,"H":0.6},"Opacity":0.85,"ClickThrough":true,"Movable":false,"Fade":true,"LastPage":0},{"Id":"' + [guid]::NewGuid() + '","Name":"Photoshop","Pages":[],"Bindings":[{"Combo":"Alt+Q","Mode":"Hold"}],"Rule":{"TitleContains":null,"ProcessName":"claude"},"Placement":{"MonitorDevice":null,"X":0.6,"Y":0.05,"W":0.38,"H":0.6},"Opacity":0.85,"ClickThrough":true,"Movable":false,"Fade":true,"LastPage":0}]}'
    [IO.File]::WriteAllText((Join-Path $Data 'config.json'), $cfg, (New-Object Text.UTF8Encoding $false))
}
$proc = Start-Process -FilePath (Resolve-Path $Exe) -ArgumentList '--data', "`"$Data`"" -PassThru
try {
    Start-Sleep -Milliseconds $WaitMs
    $proc.Refresh()
    $h = $proc.MainWindowHandle
    if ($ScrollPercent -ge 0) {
        Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
        $cond = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::IsScrollPatternAvailableProperty), $true
        $pat = $null
        foreach ($sv in $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)) {
            $p = $sv.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
            if ($p.Current.VerticallyScrollable) { $pat = $p }
        }
        $pat.SetScrollPercent(-1, $ScrollPercent)
        Start-Sleep -Milliseconds 400
    }
    $r = New-Object SmokeNative+RECT
    [SmokeNative]::GetWindowRect($h, [ref]$r) | Out-Null
    $w = $r.Right - $r.Left; $hh = $r.Bottom - $r.Top
    $bmp = New-Object System.Drawing.Bitmap $w, $hh
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size $w, $hh))
    $g.Dispose(); $bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    Write-Host "saved $Out ($w x $hh)"
}
finally {
    if (-not $Keep -and -not $proc.HasExited) { $proc.Kill() }
}
