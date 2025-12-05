# Запуск необходимых сервисов локально

Write-Host "Starting Financial News Analyzer locally..." -ForegroundColor Green

# Проверяем наличие Redis
$redisRunning = Get-Process redis-server -ErrorAction SilentlyContinue
if (-not $redisRunning) {
    Write-Host "Redis is not running. Please start Redis manually:" -ForegroundColor Yellow
    Write-Host "1. Download Redis from https://github.com/microsoftarchive/redis/releases" -ForegroundColor Yellow
    Write-Host "2. Run: redis-server" -ForegroundColor Yellow
    Write-Host "Or install via chocolatey: choco install redis-64" -ForegroundColor Yellow
}

# Проверяем наличие ClickHouse (опционально для начала)
Write-Host "Note: ClickHouse is optional for initial setup" -ForegroundColor Cyan
Write-Host "You can use mock services initially" -ForegroundColor Cyan

# Запускаем приложение
Write-Host "Starting API..." -ForegroundColor Green
Set-Location "FinancialNewsAnalyzer\src\FinancialNewsAnalyzer.Api"
dotnet run --environment Development