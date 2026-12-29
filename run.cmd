@echo off
setlocal
cd /d "%~dp0"

rem StillDeep Cinema: builds a program and runs it against the hosted demo (demo\demo-identity.enc).
rem The .NET SDK of global.json is enough.
rem
rem   run.cmd            asks which program; the box office after 10 seconds
rem   run.cmd NAME       box-office, concession, kiosk, usher, website or all
set "PROGRAM=%~1"
if not "%PROGRAM%"=="" goto :chosen
echo StillDeep Cinema
echo   1  Box office
echo   2  Concession
echo   3  Self-service kiosk
echo   4  Ticket check
echo   5  Ticketing website
echo   6  All of them
choice /C 123456 /N /T 10 /D 1 /M "Program to start (the box office in 10 seconds): "
set "PICK=%ERRORLEVEL%"
if "%PICK%"=="0" exit /b 1
set "PROGRAM=box-office"
if "%PICK%"=="2" set "PROGRAM=concession"
if "%PICK%"=="3" set "PROGRAM=kiosk"
if "%PICK%"=="4" set "PROGRAM=usher"
if "%PICK%"=="5" set "PROGRAM=website"
if "%PICK%"=="6" set "PROGRAM=all"

:chosen
if /I "%PROGRAM%"=="box-office" (call :desktop BoxOffice & goto :end)
if /I "%PROGRAM%"=="concession" (call :desktop Concession & goto :end)
if /I "%PROGRAM%"=="kiosk" (call :desktop Kiosk & goto :end)
if /I "%PROGRAM%"=="usher" (call :desktop Usher & goto :end)
if /I "%PROGRAM%"=="website" (call :website & goto :end)
if /I "%PROGRAM%"=="all" (call :all & goto :end)
echo Unknown program: %PROGRAM% (box-office, concession, kiosk, usher, website, all)
exit /b 2

:end
if not errorlevel 1 exit /b 0
echo.
echo BUILD FAILED - not started.
pause
exit /b 1

:all
for %%P in (BoxOffice Concession Kiosk Usher) do (
    call :desktop %%P
    if errorlevel 1 exit /b 1
)
call :website
exit /b %ERRORLEVEL%

:desktop
echo ====== Building %1 ======
dotnet build "Cinema\%1\StillDeep.Examples.Cinema.%1.csproj" -c Debug -v q --nologo
if errorlevel 1 exit /b 1
set "BIN=%~dp0Cinema\%1\bin\Debug\net11.0-windows"
start "%1" /D "%BIN%" "%BIN%\StillDeep.Examples.Cinema.%1.exe"
exit /b 0

:website
echo ====== Building the website ======
dotnet build Cinema\Website\StillDeep.Examples.Cinema.Website.csproj -c Debug -v q --nologo
if errorlevel 1 exit /b 1
start "Ticketing website" cmd /k dotnet run --project Cinema\Website -c Debug --no-build
echo Ticketing website: http://localhost:5290 ^(a minute to connect at most^)
timeout /t 5 /nobreak >nul
start "" http://localhost:5290
exit /b 0
