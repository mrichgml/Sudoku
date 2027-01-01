# Installs the game, starts a game in its real window, reinstalls, and uninstalls it.
# For a throwaway machine such as a build server: it changes the current user's installed copy and saved game.
param([Parameter(Mandatory)] [string] $Setup, [string] $Screenshot)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing

$installed = "$env:LOCALAPPDATA\mrichgml.Sudoku"
$save = "$env:LOCALAPPDATA\Sudoku\game.json"
$shortcuts = @("$([Environment]::GetFolderPath('Desktop'))\Sudoku.lnk", "$([Environment]::GetFolderPath('Programs'))\Sudoku.lnk")

function Assert($condition, $message) { if (-not $condition) { throw "FAILED: $message" }; Write-Host "ok: $message" }
function WaitFor($message, [scriptblock] $find) {
    foreach ($i in 1..60) { $found = & $find; if ($found) { Write-Host "ok: $message"; return $found }; Start-Sleep -Milliseconds 500 }
    throw "FAILED: $message"
}
function Install {
    $process = Start-Process $Setup '--silent' -PassThru
    Assert ($process.WaitForExit(120000) -and $process.ExitCode -eq 0) 'the installer finishes without errors'
}
function UninstallEntry {
    Get-ChildItem HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall -ErrorAction SilentlyContinue |
        Get-ItemProperty | Where-Object DisplayName -eq 'Sudoku'
}

Assert (-not (Test-Path $save)) 'there is no saved game to begin with'
Install
$shortcuts | ForEach-Object { Assert (Test-Path $_) "shortcut exists: $_" }
Assert (UninstallEntry) 'Sudoku is listed in installed apps'

Get-Process Sudoku -ErrorAction SilentlyContinue | Stop-Process
Start-Process $shortcuts[1]
$app = WaitFor 'the Start menu shortcut opens a window' { Get-Process Sudoku -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 }
Assert ($app.Path -like "$installed\*") "it runs from the install folder: $($app.Path)"

$window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
$isBeginner = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, 'Beginner')
$isButton = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)
$both = [Windows.Automation.AndCondition]::new($isBeginner, $isButton)
$button = WaitFor 'the window offers a Beginner game' { $window.FindFirst('Descendants', $both) }
$button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
WaitFor 'a game starts and is saved' { Test-Path $save } | Out-Null

if ($Screenshot) {
    Start-Sleep 2
    $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [Drawing.Bitmap]::new($area.Width, $area.Height)
    [Drawing.Graphics]::FromImage($picture).CopyFromScreen(0, 0, 0, 0, $picture.Size)
    $picture.Save($Screenshot)
}

$app.CloseMainWindow() | Out-Null
Assert ($app.WaitForExit(10000)) 'the window closes'

$before = (Get-FileHash $save).Hash
Install
Assert ((Get-FileHash $save).Hash -eq $before) 'installing again keeps the saved game'

Get-Process Sudoku -ErrorAction SilentlyContinue | Stop-Process
cmd /c (UninstallEntry).QuietUninstallString
WaitFor 'uninstalling removes the app' { -not (Test-Path "$installed\current") -and -not (UninstallEntry) } | Out-Null
$shortcuts | ForEach-Object { Assert (-not (Test-Path $_)) "shortcut is gone: $_" }
Assert ((Get-FileHash $save).Hash -eq $before) 'uninstalling keeps the saved game'
