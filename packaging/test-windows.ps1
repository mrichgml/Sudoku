# Installs the game, starts a game in its real window, installs over it, and uninstalls it.
# With -Previous, the installer of another version, it also replaces that version and is replaced by it.
# For a throwaway machine such as a build server: it changes the current user's installed copy and saved game.
param([Parameter(Mandatory)] [string] $Setup, [string] $Previous, [string] $Screenshot)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type -Namespace Win32 -Name Mouse -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
'@

$installed = "$env:LOCALAPPDATA\mrichgml.Sudoku"
$save = "$env:LOCALAPPDATA\Sudoku\game.json"
$shortcuts = @("$([Environment]::GetFolderPath('Desktop'))\Sudoku.lnk", "$([Environment]::GetFolderPath('Programs'))\Sudoku.lnk")

function Assert($condition, $message) { if (-not $condition) { throw "FAILED: $message" }; Write-Host "ok: $message" }
function WaitFor($message, [scriptblock] $find) {
    foreach ($i in 1..60) { $found = & $find; if ($found) { Write-Host "ok: $message"; return $found }; Start-Sleep -Milliseconds 500 }
    throw "FAILED: $message"
}
function Install($installer) {
    $process = Start-Process $installer '--silent' -PassThru
    Assert ($process.WaitForExit(120000) -and $process.ExitCode -eq 0) 'the installer finishes without errors'
}
function UninstallEntry {
    Get-ChildItem HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall -ErrorAction SilentlyContinue |
        Get-ItemProperty | Where-Object DisplayName -eq 'Sudoku'
}
function Button($window, [string[]] $names) {
    $isButton = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)
    $window.FindAll('Descendants', $isButton) | Where-Object { $_.Current.Name -in $names } | Select-Object -First 1
}
function Press($button) { $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function OpenWindow($process) { [Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle) }
function RunningApp { Get-Process Sudoku -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 }

# Installs the way a player does, by answering the installer's question, while the game is still open.
function InstallOver($installer) {
    $version = (Get-Item $installer).Name -replace '^Sudoku-(.+)-Windows-Setup\.exe$', '$1'
    $old = (RunningApp).Id
    $process = Start-Process $installer -PassThru
    $isSetup = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id)
    $answer = WaitFor "installing $version asks before replacing" {
        [Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $isSetup) |
            ForEach-Object { $_.FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition) } |
            Where-Object { $_.Current.Name -in 'Update', 'Downgrade', 'Repair' } | Select-Object -First 1
    }
    Write-Host "    it offers: $($answer.Current.Name)"
    # The installer draws its own buttons, which only a real click can press.
    $at = $answer.Current.BoundingRectangle
    [Win32.Mouse]::SetCursorPos($at.X + $at.Width / 2, $at.Y + $at.Height / 2) | Out-Null
    [Win32.Mouse]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    [Win32.Mouse]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
    Assert ($process.WaitForExit(120000) -and $process.ExitCode -eq 0) 'the installer finishes without errors'
    $app = WaitFor 'the new copy opens by itself' { RunningApp | Where-Object Id -ne $old }
    Assert (-not (Get-Process -Id $old -ErrorAction SilentlyContinue)) 'the old copy was closed'
    $entries = @(UninstallEntry)
    # Windows is told the version without a test suffix such as "-test.9".
    Assert ($entries.Count -eq 1 -and $entries[0].DisplayVersion -eq ($version -replace '-.*')) "installed apps lists Sudoku once, as $($entries.DisplayVersion)"
    Assert (Select-String "<version>$version</version>" "$installed\current\sq.version" -SimpleMatch -Quiet) "the installed files are version $version"
    Assert (@(Get-ChildItem $env:LOCALAPPDATA -Directory -Filter 'mrichgml.*').Count -eq 1) 'no files from the old version are left'
    WaitFor 'the game in progress is still there' { Button (OpenWindow $app) 'Pause' | Where-Object { $_.Current.IsEnabled } } | Out-Null
}

Assert (-not (Test-Path $save)) 'there is no saved game to begin with'
Install $Setup
$shortcuts | ForEach-Object { Assert (Test-Path $_) "shortcut exists: $_" }
Assert (UninstallEntry) 'Sudoku is listed in installed apps'

Get-Process Sudoku -ErrorAction SilentlyContinue | Stop-Process
Start-Process $shortcuts[1]
$app = WaitFor 'the Start menu shortcut opens a window' { RunningApp }
Assert ($app.Path -like "$installed\*") "it runs from the install folder: $($app.Path)"

Press (WaitFor 'the window offers a Beginner game' { Button (OpenWindow $app) 'Beginner' })
WaitFor 'a game starts and is saved' { Test-Path $save } | Out-Null

if ($Screenshot) {
    Start-Sleep 2
    $area = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    $picture = [Drawing.Bitmap]::new($area.Width, $area.Height)
    [Drawing.Graphics]::FromImage($picture).CopyFromScreen(0, 0, 0, 0, $picture.Size)
    $picture.Save($Screenshot)
}

if ($Previous) {
    InstallOver $Previous
    InstallOver $Setup
    $app = RunningApp
}

$app.CloseMainWindow() | Out-Null
Assert ($app.WaitForExit(10000)) 'the window closes'

$before = (Get-FileHash $save).Hash
Install $Setup
Assert ((Get-FileHash $save).Hash -eq $before) 'installing again keeps the saved game'

Get-Process Sudoku -ErrorAction SilentlyContinue | Stop-Process
cmd /c (UninstallEntry).QuietUninstallString
WaitFor 'uninstalling removes the app' { -not (Test-Path "$installed\current") -and -not (UninstallEntry) } | Out-Null
$shortcuts | ForEach-Object { Assert (-not (Test-Path $_)) "shortcut is gone: $_" }
Assert ((Get-FileHash $save).Hash -eq $before) 'uninstalling keeps the saved game'
