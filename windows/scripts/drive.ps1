# Starts the app, uses it like a person with a screen reader would, and takes pictures of its window.
# Has to run on the desktop itself, not over SSH.
#
#   drive.ps1 -App <AgenTidy.exe> -Arguments '-atHome C:\temp\home' -Steps steps.txt -Out <folder>
#
# One step per line:
#   click <id>            presses the button, switch, tab or row with this AutomationId
#   mouse <id>            the same with the real mouse pointer
#   type <id> <text>      fills in a text field
#   keys <keys>           types into the window, in SendKeys notation
#   wait <id> [seconds]   until it is there
#   gone <id> [seconds]   until it isn't
#   sleep <milliseconds>
#   shot <name>           saves <Out>\<name>.png
#   list                  writes every element: type | AutomationId | name | place
#   focus                 writes the element that has the focus
param(
  [Parameter(Mandatory = $true)][string]$App,
  [string[]]$Arguments = @(),
  [Parameter(Mandatory = $true)][string]$Steps,
  [Parameter(Mandatory = $true)][string]$Out,
  # Leaves the app open. A later run with -Attach goes on with it.
  [switch]$Keep,
  [switch]$Attach
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type -Namespace Drive -Name Win -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr window);
[DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr window, out int process);
[DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, uint data, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern bool GetWindowRect(System.IntPtr window, out RECT rect);
[DllImport("user32.dll")] public static extern bool PrintWindow(System.IntPtr window, System.IntPtr dc, uint flags);
[DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(System.IntPtr window, int attribute, out RECT rect, int size);
public struct RECT { public int Left, Top, Right, Bottom; }
'@
[Drive.Win]::SetProcessDPIAware() | Out-Null
$automation = [System.Windows.Automation.AutomationElement]
$descendants = [System.Windows.Automation.TreeScope]::Descendants
New-Item -ItemType Directory -Force $Out | Out-Null

if ($Attach) { $process = Get-Process AgenTidy | Where-Object Path -eq $App | Select-Object -First 1 }
elseif ($Arguments) { $process = Start-Process $App -ArgumentList $Arguments -PassThru }
else { $process = Start-Process $App -PassThru }
$isMine = New-Object System.Windows.Automation.PropertyCondition($automation::ProcessIdProperty, $process.Id)
foreach ($try in 1..100) {
  $process.Refresh()
  if ($process.HasExited) { throw "the app ended with $($process.ExitCode)" }
  if ($process.MainWindowHandle -ne 0) { break }
  Start-Sleep -Milliseconds 200
}
$handle = $process.MainWindowHandle
if ($handle -eq 0) { throw 'no window' }
$window = $automation::FromHandle($handle)

# Menus have a window of their own.
function Find([string]$Id) {
  $byId = New-Object System.Windows.Automation.PropertyCondition($automation::AutomationIdProperty, $Id)
  $found = $window.FindFirst($descendants, $byId)
  if ($found) { return $found }
  foreach ($other in $automation::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $isMine)) {
    $found = $other.FindFirst($descendants, $byId)
    if ($found) { return $found }
  }
}

function WaitFor([string]$Id, [bool]$IsThere = $true, [double]$Seconds = 12) {
  $end = (Get-Date).AddSeconds($Seconds)
  do {
    $found = Find $Id
    if ([bool]$found -eq $IsThere) { return $found }
    Start-Sleep -Milliseconds 120
  } while ((Get-Date) -lt $end)
  throw "$Id is $(if ($IsThere) { 'not there' } else { 'still there' })"
}

function Click([string]$Id) {
  $element = WaitFor $Id
  $pattern = $null
  foreach ($kind in 'InvokePattern', 'SelectionItemPattern', 'TogglePattern') {
    if ($element.TryGetCurrentPattern(([type]"System.Windows.Automation.$kind")::Pattern, [ref]$pattern)) {
      if ($kind -eq 'InvokePattern') { $pattern.Invoke() } elseif ($kind -eq 'TogglePattern') { $pattern.Toggle() } else { $pattern.Select() }
      return
    }
  }
  throw "$Id can't be clicked"
}

function ComeForward {
  # Its menus are windows too.
  $owner = 0
  [Drive.Win]::GetWindowThreadProcessId([Drive.Win]::GetForegroundWindow(), [ref]$owner) | Out-Null
  if ($owner -eq $process.Id) { return }
  # Windows lets a program come forward only right after a key was pressed: Alt, down and up.
  [Drive.Win]::keybd_event(0x12, 0, 0, [System.UIntPtr]::Zero); [Drive.Win]::keybd_event(0x12, 0, 2, [System.UIntPtr]::Zero)
  [Drive.Win]::SetForegroundWindow($handle) | Out-Null
  Start-Sleep -Milliseconds 200
}

function Mouse([string]$Id) {
  $element = WaitFor $Id
  ComeForward
  $pattern = $null
  if ($element.Current.IsOffscreen -and $element.TryGetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern, [ref]$pattern)) {
    $pattern.ScrollIntoView(); Start-Sleep -Milliseconds 300
  }
  $place = $element.Current.BoundingRectangle
  [Drive.Win]::SetCursorPos([int]($place.X + $place.Width / 2), [int]($place.Y + $place.Height / 2)) | Out-Null
  Start-Sleep -Milliseconds 60
  [Drive.Win]::mouse_event(2, 0, 0, 0, [System.UIntPtr]::Zero); [Drive.Win]::mouse_event(4, 0, 0, 0, [System.UIntPtr]::Zero)
  Start-Sleep -Milliseconds 60
  # Off the window, so that nothing looks hovered.
  $outer = $window.Current.BoundingRectangle
  [Drive.Win]::SetCursorPos([int]($outer.X + $outer.Width / 2), [int]$outer.Bottom + 6) | Out-Null
}

function Shoot([string]$Name) {
  $rect = New-Object Drive.Win+RECT; $outer = New-Object Drive.Win+RECT
  # Without the invisible border for resizing.
  [Drive.Win]::DwmGetWindowAttribute($handle, 9, [ref]$rect, 16) | Out-Null
  [Drive.Win]::GetWindowRect($handle, [ref]$outer) | Out-Null
  $whole = New-Object System.Drawing.Bitmap ($outer.Right - $outer.Left), ($outer.Bottom - $outer.Top)
  $graphics = [System.Drawing.Graphics]::FromImage($whole)
  $dc = $graphics.GetHdc()
  # 2 is PW_RENDERFULLCONTENT: also what isn't on screen.
  [Drive.Win]::PrintWindow($handle, $dc, 2) | Out-Null
  $graphics.ReleaseHdc($dc); $graphics.Dispose()
  $part = New-Object System.Drawing.Rectangle ($rect.Left - $outer.Left), ($rect.Top - $outer.Top), ($rect.Right - $rect.Left), ($rect.Bottom - $rect.Top)
  $picture = $whole.Clone($part, $whole.PixelFormat)
  $picture.Save((Join-Path $Out "$Name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
  $picture.Dispose(); $whole.Dispose()
}

function Describe($Element) {
  $now = $Element.Current
  $place = $now.BoundingRectangle
  # Things that aren't laid out are nowhere.
  if ($place.IsEmpty) { return '{0} | {1} | {2} | hidden' -f $now.ControlType.ProgrammaticName.Replace('ControlType.', ''), $now.AutomationId, ($now.Name -replace '\s+', ' ') }
  '{0} | {1} | {2} | {3},{4} {5}x{6}{7}' -f $now.ControlType.ProgrammaticName.Replace('ControlType.', ''), $now.AutomationId, ($now.Name -replace '\s+', ' '),
    [int]($place.X - $origin.X), [int]($place.Y - $origin.Y), [int]$place.Width, [int]$place.Height, $(if ($now.IsEnabled) { '' } else { ' (off)' })
}

try {
  foreach ($line in Get-Content $Steps -Encoding UTF8) {
    $verb, $rest = $line.Trim() -split '\s+', 2
    if (-not $verb -or $verb.StartsWith('#')) { continue }
    $first, $second = "$rest" -split '\s+', 2
    $origin = $window.Current.BoundingRectangle
    switch ($verb) {
      'click' { Click $rest }
      'mouse' { Mouse $rest }
      'type' { (WaitFor $first).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($second) }
      'keys' {
        ComeForward
        [System.Windows.Forms.SendKeys]::SendWait($rest)
      }
      'wait' { WaitFor $first $true $(if ($second) { $second } else { 12 }) | Out-Null }
      'gone' { WaitFor $first $false $(if ($second) { $second } else { 12 }) | Out-Null }
      'sleep' { Start-Sleep -Milliseconds $rest }
      'shot' { Shoot $rest; "saved $rest.png" }
      'list' { foreach ($element in $window.FindAll($descendants, [System.Windows.Automation.Condition]::TrueCondition)) { Describe $element } }
      'focus' { Describe $automation::FocusedElement }
      default { throw "unknown step: $line" }
    }
    if ($process.HasExited) { throw "the app ended with $($process.ExitCode) after: $line" }
  }
} catch {
  "FAILED at '$line': $($_.Exception.Message)"
  if (-not $process.HasExited) { Shoot 'failed' }
} finally {
  if (-not $Keep -and -not $process.HasExited) { $process.CloseMainWindow() | Out-Null; if (-not $process.WaitForExit(5000)) { $process.Kill() } }
}
