FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/FinancialNewsAnalyzer.Api/FinancialNewsAnalyzer.Api.csproj", "src/FinancialNewsAnalyzer.Api/"]
COPY ["src/FinancialNewsAnalyzer.Application/FinancialNewsAnalyzer.Application.csproj", "src/FinancialNewsAnalyzer.Application/"]
COPY ["src/FinancialNewsAnalyzer.Domain/FinancialNewsAnalyzer.Domain.csproj", "src/FinancialNewsAnalyzer.Domain/"]
COPY ["src/FinancialNewsAnalyzer.Infrastructure/FinancialNewsAnalyzer.Infrastructure.csproj", "src/FinancialNewsAnalyzer.Infrastructure/"]
RUN dotnet restore "src/FinancialNewsAnalyzer.Api/FinancialNewsAnalyzer.Api.csproj"
COPY . .
WORKDIR "/src/src/FinancialNewsAnalyzer.Api"
RUN dotnet build "FinancialNewsAnalyzer.Api.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "FinancialNewsAnalyzer.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "FinancialNewsAnalyzer.Api.dll"]