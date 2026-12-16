# 빌드: powershell -File build.ps1 — HuPrint.exe 를 만든다(.NET Framework 4 + 윈도우 기본 블루투스 WinRT)
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
$wm = "$env:WINDIR\System32\WinMetadata"
$refs = @("/r:$wpf\PresentationFramework.dll", "/r:$wpf\PresentationCore.dll", "/r:$wpf\WindowsBase.dll", "/r:$fw\System.Core.dll", "/r:$fw\System.Xaml.dll", "/r:$fw\System.dll",
  "/r:$fw\System.Runtime.dll", "/r:$fw\System.Runtime.WindowsRuntime.dll", "/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
  "/r:$wm\Windows.Devices.winmd", "/r:$wm\Windows.Foundation.winmd", "/r:$wm\Windows.Storage.winmd", "/r:$wm\Windows.Networking.winmd")
$common = @("/nologo", "/codepage:65001", "/target:winexe", "/optimize+", "/win32icon:$PSScriptRoot\icon\huprint.ico", "/resource:$PSScriptRoot\icon\huprint.png,huprint.png")
& "$fw\csc.exe" @common "/out:$PSScriptRoot\HuPrint.exe" @refs "$PSScriptRoot\src\HuPrint.cs" "$PSScriptRoot\src\Proto.cs" "$PSScriptRoot\src\Ble.cs" "$PSScriptRoot\src\SelfTest.cs" "$PSScriptRoot\src\HuromAd.cs" "$PSScriptRoot\src\Qr.cs"
exit $LASTEXITCODE
