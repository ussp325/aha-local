@echo off
setlocal
pushd "%~dp0"
echo Close the game and aha before this optional test. Do not switch windows for 12 seconds.
echo Only isolated test windows are used. No real game is launched.
if not exist build\aha.exe call build.cmd
if errorlevel 1 exit /b 1
call tests\fixture-build.cmd
if errorlevel 1 exit /b 1
pushd build\fixtures
for %%N in (StarRailLauncher StarRail) do (
  start "" /wait "%~dp0build\fixtures\%%N.exe" "%%N.txt"
  if errorlevel 1 exit /b 1
)
echo All foreground tests passed.
popd
popd
exit /b 0
