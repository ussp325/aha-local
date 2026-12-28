# 可选 EXE 演示模式启动测试，仅关闭本次新启动且标题明确为演示的窗口。
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -LiteralPath $PSScriptRoot)

$exe=(Resolve-Path -LiteralPath '.\build\aha.exe').Path
if(Get-Process -Name 'aha' -ErrorAction SilentlyContinue){throw 'An instance already exists, leave it untouched.'}
$real=Join-Path $env:LOCALAPPDATA 'aha-LocalClock'
$before=Test-Path -LiteralPath $real
$lines=@()
$proc=Start-Process -FilePath $exe -ArgumentList '--demo' -WorkingDirectory (Split-Path -LiteralPath $exe) -PassThru -WindowStyle Hidden
if(!$proc.WaitForInputIdle(12000)){throw 'Did not become idle.'}
Start-Sleep -Milliseconds 950
$proc.Refresh()
if($proc.HasExited){throw "Initial instance exited $($proc.ExitCode)"}
$again=Start-Process -FilePath $exe -ArgumentList '--demo' -WorkingDirectory (Split-Path -LiteralPath $exe) -WindowStyle Hidden -PassThru
if(!$again.WaitForExit(6500) -or $again.ExitCode -ne 0){throw 'Second instance did not exit normally.'}
Start-Sleep -Milliseconds 600
$proc.Refresh()
if($proc.MainWindowHandle -eq 0 -or $proc.MainWindowTitle -notlike '*演示*' -or $proc.Path -ne $exe){throw "Demo window not found. Test PID $($proc.Id)"}
$lines+="[通过] 直接启动 build\aha.exe --demo 并响应，标题为 $($proc.MainWindowTitle)"
$lines+='[通过] 第二次启动演示实例正常返回，原窗口仍运行'
if(!$proc.CloseMainWindow() -or !$proc.WaitForExit(8000) -or $proc.ExitCode -ne 0){throw 'Demo window did not stop.'}
$lines+='[通过] 关闭测试窗口后程序退出码为 0'
if(!$before -and !(Test-Path -LiteralPath $real)){$lines+='[通过] 启动前后均没有创建真实数据目录'}
$lines | Set-Content -LiteralPath 'build\exe-results.txt' -Encoding utf8
$lines
