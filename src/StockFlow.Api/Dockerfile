# Build from the root of the repository: docker build -f src/StockFlow.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# The project files first, so a change in the code does not download the packages again.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/StockFlow.Domain/StockFlow.Domain.csproj src/StockFlow.Domain/
COPY src/StockFlow.Application/StockFlow.Application.csproj src/StockFlow.Application/
COPY src/StockFlow.Infrastructure/StockFlow.Infrastructure.csproj src/StockFlow.Infrastructure/
COPY src/StockFlow.Api/StockFlow.Api.csproj src/StockFlow.Api/
RUN dotnet restore src/StockFlow.Api/StockFlow.Api.csproj

COPY src/ src/
RUN dotnet publish src/StockFlow.Api/StockFlow.Api.csproj --no-restore -c Release -o /app -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The non-root user that the image already has.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "StockFlow.Api.dll"]
