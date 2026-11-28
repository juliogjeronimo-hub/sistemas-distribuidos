# ─── Stage 1: build ───────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./

COPY src/building-blocks/AgroLens.BuildingBlocks.Auth/AgroLens.BuildingBlocks.Auth.csproj \
     src/building-blocks/AgroLens.BuildingBlocks.Auth/
COPY src/building-blocks/AgroLens.BuildingBlocks.Contracts/AgroLens.BuildingBlocks.Contracts.csproj \
     src/building-blocks/AgroLens.BuildingBlocks.Contracts/
COPY src/building-blocks/AgroLens.BuildingBlocks.Messaging/AgroLens.BuildingBlocks.Messaging.csproj \
     src/building-blocks/AgroLens.BuildingBlocks.Messaging/
COPY src/building-blocks/AgroLens.BuildingBlocks.Messaging.RabbitMq/AgroLens.BuildingBlocks.Messaging.RabbitMq.csproj \
     src/building-blocks/AgroLens.BuildingBlocks.Messaging.RabbitMq/
COPY src/Images/AgroLens.Images.Domain/AgroLens.Images.Domain.csproj \
     src/Images/AgroLens.Images.Domain/
COPY src/Images/AgroLens.Images.Application/AgroLens.Images.Application.csproj \
     src/Images/AgroLens.Images.Application/
COPY src/Images/AgroLens.Images.Infrastructure/AgroLens.Images.Infrastructure.csproj \
     src/Images/AgroLens.Images.Infrastructure/
COPY src/Images/AgroLens.Images.Api/AgroLens.Images.Api.csproj \
     src/Images/AgroLens.Images.Api/

RUN dotnet restore src/Images/AgroLens.Images.Api/AgroLens.Images.Api.csproj

COPY src/ src/

RUN dotnet build src/Images/AgroLens.Images.Api/AgroLens.Images.Api.csproj \
    --no-restore \
    --configuration Release

# ─── Stage 2: publish ─────────────────────────────────────────────────────────
FROM build AS publish

RUN dotnet publish src/Images/AgroLens.Images.Api/AgroLens.Images.Api.csproj \
    --no-build \
    --configuration Release \
    --self-contained false \
    --output /app/publish

# ─── Stage 3: final ───────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data/images \
    && chown $APP_UID /data/images

WORKDIR /app

COPY --from=publish /app/publish .

USER $APP_UID

EXPOSE 8080

ENTRYPOINT ["dotnet", "AgroLens.Images.Api.dll"]
