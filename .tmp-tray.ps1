Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class WinEnum {
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
}
"@

$target = 30740
$callback = [WinEnum+EnumProc]{
    param($hWnd, $lParam)
    $pidOut = 0
    [void][WinEnum]::GetWindowThreadProcessId($hWnd, [ref]$pidOut)
    if ($pidOut -eq $target) {
        $title = New-Object System.Text.StringBuilder 256
        [void][WinEnum]::GetWindowText($hWnd, $title, $title.Capacity)
        $rect = New-Object WinEnum+RECT
        [void][WinEnum]::GetWindowRect($hWnd, [ref]$rect)
        $visible = [WinEnum]::IsWindowVisible($hWnd)
        Write-Output ("visible={0} title={1} rect={2},{3} {4}x{5}" -f $visible, $title.ToString(), $rect.Left, $rect.Top, ($rect.Right-$rect.Left), ($rect.Bottom-$rect.Top))
    }
    return $true
}
[void][WinEnum]::EnumWindows($callback, [IntPtr]::Zero)
