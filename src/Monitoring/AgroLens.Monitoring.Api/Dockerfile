FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./

COPY src/building-blocks/AgroLens.BuildingBlocks.Auth/AgroLens.BuildingBlocks.Auth.csproj \
     src/building-blocks/AgroLens.BuildingBlocks.Auth/
COPY src/Monitoring/AgroLens.Monitoring.Domain/AgroLens.Monitoring.Domain.csproj \
     src/Monitoring/AgroLens.Monitoring.Domain/
COPY src/Monitoring/AgroLens.Monitoring.Application/AgroLens.Monitoring.Application.csproj \
     src/Monitoring/AgroLens.Monitoring.Application/
COPY src/Monitoring/AgroLens.Monitoring.Infrastructure/AgroLens.Monitoring.Infrastructure.csproj \
     src/Monitoring/AgroLens.Monitoring.Infrastructure/
COPY src/Monitoring/AgroLens.Monitoring.Api/AgroLens.Monitoring.Api.csproj \
     src/Monitoring/AgroLens.Monitoring.Api/

RUN dotnet restore src/Monitoring/AgroLens.Monitoring.Api/AgroLens.Monitoring.Api.csproj

COPY src/ src/

RUN dotnet build src/Monitoring/AgroLens.Monitoring.Api/AgroLens.Monitoring.Api.csproj \
    --no-restore \
    --configuration Release

FROM build AS publish

RUN dotnet publish src/Monitoring/AgroLens.Monitoring.Api/AgroLens.Monitoring.Api.csproj \
    --no-build \
    --configuration Release \
    --self-contained false \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

COPY --from=publish /app/publish .

USER $APP_UID

EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=3s --retries=5 \
    CMD curl -fs http://localhost:8080/health/ready || exit 1

ENTRYPOINT ["dotnet", "AgroLens.Monitoring.Api.dll"]
