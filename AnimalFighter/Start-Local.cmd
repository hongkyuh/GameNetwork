@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"
for %%F in (redis-server.exe mongod.exe) do (
    if not exist "Build\DbTools\%%F" (
        echo Build\DbTools\%%F 파일을 찾지 못했습니다.
        echo 제출 ZIP 전체를 새 폴더에 풀어 주세요. 소스만 받았다면 README.md의 DB 실행 방법을 확인하세요.
        pause
        exit /b 1
    )
)
if not exist "Build\DbTools\mysqld.exe" if not exist "%ProgramFiles%\MySQL\MySQL Server 8.4\bin\mysqld.exe" (
    echo 이 실행 방식에는 MySQL Server 8.4가 필요합니다. README.md의 DB 실행 방법을 확인하세요.
    pause
    exit /b 1
)

set "DATA_DIR=Build\LocalData"
if not exist "Build\LocalData\" if /i not "%CD:\OneDrive\=%"=="%CD%" set "DATA_DIR=%LOCALAPPDATA%\AnimalFighter\LocalData"

if exist "Build\Server\AnimalFighter.Server.exe" (
    "Build\Server\AnimalFighter.Server.exe" --local-db "Build\DbTools" --data "%DATA_DIR%"
) else (
    dotnet run --project Server -- --local-db "Build\DbTools" --data "%DATA_DIR%"
)
if errorlevel 1 (
    pause
    exit /b 1
)
exit /b 0
