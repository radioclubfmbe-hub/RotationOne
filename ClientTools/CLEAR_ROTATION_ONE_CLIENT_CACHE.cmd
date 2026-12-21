@echo off
setlocal
set CACHE=%LOCALAPPDATA%\VersuzMusicPlanner\RemoteCache
if exist "%CACHE%" (
  rmdir /s /q "%CACHE%"
  echo Clientcache verwijderd. Het centrale serverproject blijft onaangeroerd.
) else (
  echo Geen clientcache gevonden.
)
pause
