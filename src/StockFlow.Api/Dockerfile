# Build from the root of the repository: docker build -f src/StockFlow.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# The project files first, so a change in the code does not download the packages again.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/StockFlow.Domain/StockFlow.Domain.csproj src/StockFlow.Domain/
COPY src/StockFlow.Application/StockFlow.Application.csproj src/StockFlow.Application/
COPY src/StockFlow.Infrastructure/StockFlow.Infrastructure.csproj src/StockFlow.Infrastructure/
COPY src/StockFlow.Api/StockFlow.Api.csproj src/StockFlow.Api/
# ReadyToRun compiles ahead the code of the project and of its packages, for the processor of the machine that builds
# the image. With the 0.1 CPU of the public demonstration, the Api answers in about 20 s instead of 30, but the build
# takes almost a minute more: only the deploy turns it on, and docker compose builds without it (ADR 0016).
ARG READY_TO_RUN=false
# A security advisory published after a release must not break the image of whoever clones the project: here the
# audit of the packages only warns, and the CI job build-test is the one that fails (#84).
RUN dotnet restore src/StockFlow.Api/StockFlow.Api.csproj --use-current-runtime -p:PublishReadyToRun=$READY_TO_RUN \
    -p:TreatWarningsAsErrors=false

# Only the projects of this image, so a change in the Worker does not build it again.
COPY src/StockFlow.Domain/ src/StockFlow.Domain/
COPY src/StockFlow.Application/ src/StockFlow.Application/
COPY src/StockFlow.Infrastructure/ src/StockFlow.Infrastructure/
COPY src/StockFlow.Api/ src/StockFlow.Api/
# The CI job build-test fails on any warning. Here a newer SDK with new analyzers must not break the image of
# whoever clones the project months later.
RUN dotnet publish src/StockFlow.Api/StockFlow.Api.csproj --no-restore --use-current-runtime --self-contained false \
    -c Release -o /app -p:UseAppHost=false -p:PublishReadyToRun=$READY_TO_RUN -p:TreatWarningsAsErrors=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The non-root user that the image already has.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "StockFlow.Api.dll"]
