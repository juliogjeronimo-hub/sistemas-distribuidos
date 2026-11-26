# ─── Stage 1: build ───────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./

COPY src/building-blocks/AgroLens.BuildingBlocks.Auth/AgroLens.BuildingBlocks.Auth.csproj \
     src/building-blocks/AgroLens.BuildingBlocks.Auth/
COPY src/Catalog/AgroLens.Catalog.Domain/AgroLens.Catalog.Domain.csproj \
     src/Catalog/AgroLens.Catalog.Domain/
COPY src/Catalog/AgroLens.Catalog.Application/AgroLens.Catalog.Application.csproj \
     src/Catalog/AgroLens.Catalog.Application/
COPY src/Catalog/AgroLens.Catalog.Infrastructure/AgroLens.Catalog.Infrastructure.csproj \
     src/Catalog/AgroLens.Catalog.Infrastructure/
COPY src/Catalog/AgroLens.Catalog.Api/AgroLens.Catalog.Api.csproj \
     src/Catalog/AgroLens.Catalog.Api/

RUN dotnet restore src/Catalog/AgroLens.Catalog.Api/AgroLens.Catalog.Api.csproj

COPY src/ src/

RUN dotnet build src/Catalog/AgroLens.Catalog.Api/AgroLens.Catalog.Api.csproj \
    --no-restore \
    --configuration Release

# ─── Stage 2: publish ─────────────────────────────────────────────────────────
FROM build AS publish

RUN dotnet publish src/Catalog/AgroLens.Catalog.Api/AgroLens.Catalog.Api.csproj \
    --no-build \
    --configuration Release \
    --self-contained false \
    --output /app/publish

# ─── Stage 3: final ───────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

COPY --from=publish /app/publish .

USER $APP_UID

EXPOSE 8080

ENTRYPOINT ["dotnet", "AgroLens.Catalog.Api.dll"]
