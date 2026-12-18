# Наскрізна перевірка «Шпаргалки»: запускає програму з тимчасовими даними й натискає клавіші через SendInput.
# Поки працює (~15 с), нічого не друкуй.
param(
    [string]$Exe = "$PSScriptRoot\..\src\Shpargalka\bin\Debug\net10.0-windows\Shpargalka.exe",
    [switch]$KeepData,
    [string]$Shot = ''
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Path "$PSScriptRoot\SmokeNative.cs"

$trace = Join-Path $env:TEMP 'shpg-smoke-trace.log'
Set-Content $trace ''
function Step([string]$t) { Add-Content $trace ((Get-Date -Format 'HH:mm:ss.fff') + ' ' + $t) }
$results = New-Object System.Collections.Generic.List[string]
$failures = 0
function Check([string]$name, [bool]$ok) {
    $line = ("{0}  {1}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name); $script:results.Add($line); Write-Host $line
    if (-not $ok) { $script:failures++ }
}
function Pump([int]$ms) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $ms) { [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 15 }
}
function EnsureFocus { if ([SmokeNative]::GetForegroundWindow() -ne $form.Handle) { throw 'Тестове вікно втратило фокус — перевірку зупинено, щоб не друкувати в інші вікна' } }
function Down([int]$vk) { Step ('down ' + $vk); EnsureFocus; [SmokeNative]::Key($vk, $true); Pump 60 }
function Up([int]$vk) { [SmokeNative]::Key($vk, $false); Pump 60 }
function Save-Screen([string]$path) {
    $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
    $g.Dispose(); $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}
function StatsCount([string]$id) {
    $p = Join-Path $data 'stats.json'
    if (-not (Test-Path $p)) { return 0 }
    $j = Get-Content $p -Raw -Encoding UTF8 | ConvertFrom-Json
    $n = 0; if ($j.$id) { $j.$id.PSObject.Properties | ForEach-Object { $n += [int]$_.Value } }
    return $n
}
function Magenta([System.Drawing.Rectangle]$r) {
    $bmp = New-Object System.Drawing.Bitmap $r.Width, $r.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r.X, $r.Y, 0, 0, $bmp.Size); $g.Dispose()
    $sum = 0; for ($y = 0; $y -lt $r.Height; $y += 4) { for ($x = 0; $x -lt $r.Width; $x += 4) { $c = $bmp.GetPixel($x, $y); $sum += (($c.R + $c.B) / 2 - $c.G) } }
    $bmp.Dispose(); return $sum
}
function Visible { return ([SmokeNative]::Overlays($proc.Id, $true)).Length -gt 0 }
function WaitVisible([int]$max) { $sw = [Diagnostics.Stopwatch]::StartNew(); while ($sw.ElapsedMilliseconds -lt $max) { if (Visible) { Write-Host ('  видно через ' + $sw.ElapsedMilliseconds + ' мс'); return $true }; Pump 10 }; return $false }

function New-TestImage([string]$path, [string]$text, [System.Drawing.Color]$bg) {
    $bmp = New-Object System.Drawing.Bitmap 600, 400
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear($bg)
    $font = New-Object System.Drawing.Font 'Segoe UI', 64, ([System.Drawing.FontStyle]::Bold)
    $g.DrawString($text, $font, [System.Drawing.Brushes]::Black, 40, 130)
    $g.Dispose(); $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

$data = Join-Path $env:TEMP ("shpg-smoke-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force (Join-Path $data 'images') | Out-Null
New-TestImage (Join-Path $data 'images\p1.png') 'ТЕСТ 1' ([System.Drawing.Color]::Gold)
New-TestImage (Join-Path $data 'images\p2.png') 'ТЕСТ 2' ([System.Drawing.Color]::LightGreen)
New-TestImage (Join-Path $data 'images\fade.png') '' ([System.Drawing.Color]::Magenta)
$fadeId = [guid]::NewGuid().ToString()
$thruId = [guid]::NewGuid().ToString(); $moveId = [guid]::NewGuid().ToString()
$scr = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
# «Крізь» накриває кнопку тестового вікна (вікно: 100,100 500×200; кнопка внизу)
$inv = [Globalization.CultureInfo]::InvariantCulture
$thruX = (90 / $scr.Width).ToString($inv); $thruY = (200 / $scr.Height).ToString($inv); $thruW = (300 / $scr.Width).ToString($inv); $thruH = (200 / $scr.Height).ToString($inv)
$sheetId = [guid]::NewGuid().ToString()
$config = @"
{"Version":1,"Autostart":false,"Sheets":[{"Id":"$sheetId","Name":"Тест","Pages":[{"ImageFile":"p1.png","Crop":null},{"ImageFile":"p2.png","Crop":null}],
"Bindings":[{"Combo":"Alt+Q","Mode":"Hold"},{"Combo":"F9","Mode":"Toggle"},{"Combo":"CapsLock","Mode":"Hold"}],"Rule":{"TitleContains":null,"ProcessName":null},
"Placement":{"MonitorDevice":null,"X":0.6,"Y":0.05,"W":0.38,"H":0.6},"Opacity":0.85,"ClickThrough":true,"Movable":false,"Fade":false,"LastPage":0},
{"Id":"$fadeId","Name":"Плавна","Pages":[{"ImageFile":"fade.png","Crop":null}],"Bindings":[{"Combo":"F8","Mode":"Toggle"}],"Rule":{"TitleContains":null,"ProcessName":null},
"Placement":{"MonitorDevice":null,"X":0.3,"Y":0.55,"W":0.15,"H":0.15},"Opacity":1.0,"ClickThrough":true,"Movable":false,"Fade":true,"LastPage":0},
{"Id":"$thruId","Name":"Крізь","Pages":[{"ImageFile":"p1.png","Crop":null}],"Bindings":[{"Combo":"F7","Mode":"Toggle"}],"Rule":{"TitleContains":null,"ProcessName":null},
"Placement":{"MonitorDevice":null,"X":$thruX,"Y":$thruY,"W":$thruW,"H":$thruH},"Opacity":0.85,"ClickThrough":true,"Movable":false,"Fade":false,"LastPage":0},
{"Id":"$moveId","Name":"Рухома","Pages":[{"ImageFile":"p2.png","Crop":null}],"Bindings":[{"Combo":"F6","Mode":"Toggle"}],"Rule":{"TitleContains":null,"ProcessName":null},
"Placement":{"MonitorDevice":null,"X":0.05,"Y":0.55,"W":0.15,"H":0.15},"Opacity":0.85,"ClickThrough":true,"Movable":true,"Fade":false,"LastPage":0}]}
"@
[IO.File]::WriteAllText((Join-Path $data 'config.json'), $config, (New-Object Text.UTF8Encoding $false))

Write-Host "Перевірка почнеться через 3 с. Не друкуй, не клацай і не чіпай мишку ~20 с." -ForegroundColor Yellow
Start-Sleep -Seconds 3

Step 'start-process'
$capsAtStart = [Console]::CapsLock
$env:SHPG_TRACE = '1'
$proc = Start-Process -FilePath (Resolve-Path $Exe) -ArgumentList '--tray', '--data', "`"$data`"" -PassThru
try {
    $form = New-Object System.Windows.Forms.Form
    $form.Text = 'Shpargalka smoke'; $form.Width = 500; $form.Height = 200; $form.StartPosition = 'Manual'; $form.Left = 100; $form.Top = 100
    $box = New-Object System.Windows.Forms.TextBox
    $box.Dock = 'Fill'; $box.Multiline = $true
    $form.Controls.Add($box)
    $btn = New-Object System.Windows.Forms.Button
    $btn.Text = 'Під шпаргалкою'; $btn.Dock = 'Bottom'; $btn.Height = 60
    $script:clicked = 0
    $btn.Add_Click({ $script:clicked++ })
    $form.Controls.Add($btn)
    $script:keys = New-Object System.Collections.Generic.List[string]
    $form.KeyPreview = $true
    $form.Add_KeyDown({ param($s, $e) $script:keys.Add($e.KeyData.ToString()) })
    Step 'form-show'
    $form.Show(); $form.TopMost = $true; Step 'pump'; Pump 1500; Step 'alt-trick'
    [SmokeNative]::Key(0xE8, $true); [SmokeNative]::Key(0xE8, $false)   # «порожня» клавіша — дозвіл на SetForegroundWindow (Alt тут відкрив би меню вікна)
    Step 'setfg'; [SmokeNative]::SetForegroundWindow($form.Handle) | Out-Null; $box.Focus() | Out-Null; Step 'pump2'; Pump 300; Step 'checks'
    Check 'тестове вікно у фокусі' ([SmokeNative]::GetForegroundWindow() -eq $form.Handle)
    EnsureFocus

    # 1. Hold Alt+Q
    Down 0x12; Down 0x51
    $sw = [Diagnostics.Stopwatch]::StartNew(); $seen = WaitVisible 2000; $ms = $sw.ElapsedMilliseconds
    Check 'Alt+Q (тримати): шпаргалку видно' $seen
    Check ("перший показ швидше 100 мс [$ms мс]") ($ms -lt 100)
    Check 'Alt+Q: фокус не втік' ([SmokeNative]::GetForegroundWindow() -eq $form.Handle)
    Up 0x51; Up 0x12; Pump 250
    Check 'відпустив Alt+Q: шпаргалка зникла' (-not (Visible))
    Check 'Alt+Q: у полі немає «q»' (-not ($box.Text.ToLower().Contains('q') -or $box.Text.ToLower().Contains('й')))

    # 2. Alt відпущено раніше за Q
    Down 0x12; Down 0x51; Pump 200; Up 0x12; Pump 200
    Check 'відпустив Alt раніше: шпаргалка зникла' (-not (Visible))
    Up 0x51; Pump 100
    Check 'Alt раніше: «q» не надрукувалась' (-not ($box.Text.ToLower().Contains('q') -or $box.Text.ToLower().Contains('й')))

    # 3. Toggle F9 (вікно вже створене — тут міряємо швидкість)
    Down 0x78; Up 0x78
    $sw = [Diagnostics.Stopwatch]::StartNew(); $seen = WaitVisible 1000; $ms = $sw.ElapsedMilliseconds
    Check 'F9 (перемикач): шпаргалку видно' $seen
    if ($Shot) { Pump 200; Save-Screen $Shot }
    Check ("F9: з'явилась швидше 100 мс [$ms мс]") ($ms -lt 100)
    Down 0x41; Up 0x41; Down 0x42; Up 0x42; Pump 200
    Check ('друк при видимій шпаргалці йде у вікно [' + $box.Text + ']') ($box.Text.Length -eq 2)
    Down 0x78; Up 0x78; Pump 250
    Check 'F9 вдруге: шпаргалка зникла' (-not (Visible))

    # 4. Клавіша без призначення проходить
    Down 0x43; Up 0x43; Pump 150
    Check ('звичайна клавіша проходить [' + $box.Text + ']') ($box.Text.Length -eq 3)

    # 5. Alt після поглинутої клавіші не активує меню (вікно лишається у фокусі, поле приймає текст)
    Down 0x12; Down 0x51; Up 0x51; Up 0x12; Pump 150
    Down 0x44; Up 0x44; Pump 150
    Check ('після Alt+Q меню не перехопило друк [' + $box.Text + ']') ($box.Text.Length -eq 4)

    # 6. Гортання стрілкою, поки тримаю Alt+Q
    $box.SelectionStart = 0; $box.SelectionLength = 0
    Down 0x12; Down 0x51; Pump 150; Down 0x27; Up 0x27; Pump 150
    Check 'стрілка при утриманні: курсор у полі не зрушив' ($box.SelectionStart -eq 0)
    Check 'стрілка при утриманні: шпаргалку видно' (Visible)
    Up 0x51; Up 0x12; Pump 1400
    $cfg = Get-Content (Join-Path $data 'config.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    Check ('номер сторінки збережено [LastPage=' + $cfg.Sheets[0].LastPage + ']') ($cfg.Sheets[0].LastPage -eq 1)

    # 7. Ctrl+Alt+→ без видимої шпаргалки проходить у програму
    $script:keys.Clear()
    Down 0x11; Down 0x12; Down 0x27; Up 0x27; Up 0x12; Up 0x11; Pump 150
    Check ('Ctrl+Alt+→ без шпаргалки дійшло до вікна [' + ($script:keys -join ',') + ']') (($script:keys -join ',') -match 'Right')

    # 8. Лічильник: 300 мс рахується, 60 мс — ні
    $before = StatsCount $sheetId
    Down 0x78; Up 0x78; Pump 350; Down 0x78; Up 0x78; Pump 300
    $mid = StatsCount $sheetId
    Check ("показ 300 мс пораховано [$before → $mid]") ($mid -eq $before + 1)
    [SmokeNative]::Key(0x78, $true); [SmokeNative]::Key(0x78, $false); Pump 40; [SmokeNative]::Key(0x78, $true); [SmokeNative]::Key(0x78, $false); Pump 400
    $after = StatsCount $sheetId
    Check ("показ 40 мс не пораховано [$mid → $after]") ($after -eq $mid)

    # 9. Плавна поява (150 мс)
    $sb = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $fr = New-Object System.Drawing.Rectangle ([int]($sb.Width * 0.3 + 10)), ([int]($sb.Height * 0.55 + 10)), 60, 40
    $base = Magenta $fr
    [SmokeNative]::Key(0x77, $true); [SmokeNative]::Key(0x77, $false)
    $sw = [Diagnostics.Stopwatch]::StartNew(); $samples = @()
    while ($sw.ElapsedMilliseconds -lt 400) { $samples += ,@($sw.ElapsedMilliseconds, (Magenta $fr)); [System.Windows.Forms.Application]::DoEvents() }
    $final = $samples[-1][1]
    $early = @($samples | Where-Object { $_[0] -ge 20 -and $_[0] -le 110 -and $_[1] -gt $base + ($final - $base) * 0.1 -and $_[1] -lt $base + ($final - $base) * 0.9 })
    Write-Host ('  кадри: ' + (($samples | ForEach-Object { '' + $_[0] + 'мс=' + [int](($_[1] - $base) * 100 / [Math]::Max(1, $final - $base)) + '%' }) -join ' '))
    Check ('плавна поява: є проміжні кадри (' + $early.Count + ')') ($early.Count -ge 1)
    [SmokeNative]::Key(0x77, $true); [SmokeNative]::Key(0x77, $false); Pump 400
    Check 'плавна шпаргалка зникла' (-not (Visible))

    # 10. CapsLock як «тримати» не вмикає великі літери
    $caps = [Console]::CapsLock
    Down 0x14; $capsSeen = WaitVisible 500; Up 0x14; Pump 200
    Check 'CapsLock (тримати): шпаргалку видно' $capsSeen
    Check 'CapsLock не перемкнув великі літери' ([Console]::CapsLock -eq $caps)
    Check 'відпустив CapsLock: шпаргалка зникла' (-not (Visible))

    # 11. Клік крізь шпаргалку на кнопку під нею
    $old = New-Object SmokeNative+POINT; [SmokeNative]::GetCursorPos([ref]$old) | Out-Null
    $br = $btn.RectangleToScreen($btn.ClientRectangle)
    Down 0x76; Up 0x76; Pump 200
    Check 'шпаргалка «Крізь» над кнопкою видна' (Visible)
    [SmokeNative]::Click($br.X + 60, $br.Y + 30); Pump 250
    Check ('клік пройшов крізь шпаргалку на кнопку [' + $script:clicked + ']') ($script:clicked -eq 1)
    Down 0x76; Up 0x76; Pump 150

    # 12. «Можна рухати»: перетягування зберігає нове місце
    Down 0x75; Up 0x75; Pump 250
    $mx = [int]($scr.Width * 0.125); $my = [int]($scr.Height * 0.625)
    [SmokeNative]::MouseDrag($mx, $my, $mx + 200, $my - 100); Pump 600
    [SmokeNative]::SetCursorPos($old.X, $old.Y) | Out-Null
    $cfg = Get-Content (Join-Path $data 'config.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $pm = ($cfg.Sheets | Where-Object { $_.Id -eq $moveId }).Placement
    Check ('рухому шпаргалку перетягнуто [X=' + [math]::Round($pm.X, 3) + ' Y=' + [math]::Round($pm.Y, 3) + ']') ($pm.X -gt 0.1 -and $pm.Y -lt 0.5)
    Down 0x75; Up 0x75; Pump 150
    $form.Close()
}
finally {
    foreach ($k in 0x12, 0x11, 0x10, 0x51, 0x78, 0x77, 0x76, 0x75, 0x14, 0x25, 0x27) { [SmokeNative]::Key($k, $false) }
    if (-not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit(3000) | Out-Null }
    if ([Console]::CapsLock -ne $capsAtStart) { [SmokeNative]::Key(0x14, $true); [SmokeNative]::Key(0x14, $false) }   # повернути CapsLock, як був
    if (-not $KeepData) { Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue }
}
Write-Host ("Підсумок: {0} з {1} пройшли" -f ($results.Count - $failures), $results.Count)
exit $failures
