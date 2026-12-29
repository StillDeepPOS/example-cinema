@echo off
setlocal
cd /d "%~dp0"

rem Build and test StillDeep Cinema from a plain clone: the .NET SDK of global.json and the StillDeep
rem packages committed in Core\ are enough (no database, no server). To RUN the
rem demo: run.cmd (hosted demo), see README.md.
rem
rem   build.cmd              Release build + tests
rem   build.cmd -c Debug     another configuration
rem   build.cmd --no-test    build only

set "CONFIG=Release"
set "RUN_TESTS=1"

:parse
if "%~1"=="" goto run
if /I "%~1"=="-c" (set "CONFIG=%~2" & shift & shift & goto parse)
if /I "%~1"=="--no-test" (set "RUN_TESTS=0" & shift & goto parse)
echo Unknown argument: %~1
exit /b 2

:run
echo ====== Build (%CONFIG%) ======
dotnet build StillDeep.Examples.Cinema.slnx -c %CONFIG% --nologo
if errorlevel 1 goto failed

if "%RUN_TESTS%"=="0" goto done
echo ====== Tests ======
dotnet test Tests\StillDeep.Examples.Cinema.Tests -c %CONFIG% --nologo
if errorlevel 1 goto failed
dotnet test Tests\StillDeep.Examples.Cinema.Website.Tests -c %CONFIG% --nologo
if errorlevel 1 goto failed

:done
echo.
echo OK.
exit /b 0

:failed
echo.
echo FAILED.
exit /b 1
