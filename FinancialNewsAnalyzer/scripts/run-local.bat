@echo off
echo Starting Financial News Analyzer locally...

REM Создаем папку для логов
if not exist "logs" mkdir logs

echo 1. Restoring packages...
dotnet restore

echo 2. Building solution...
dotnet build --configuration Debug

echo.
echo 3. Starting API...
echo.
echo Note: Make sure ClickHouse is running on localhost:8123
echo Note: Redis is optional for initial setup
echo.

cd src\FinancialNewsAnalyzer.Api
dotnet run --environment Development

pause