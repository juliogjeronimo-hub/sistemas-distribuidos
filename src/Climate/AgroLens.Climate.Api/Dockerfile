FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./

COPY src/building-blocks/AgroLens.BuildingBlocks.Auth/AgroLens.BuildingBlocks.Auth.csproj \
     src/building-blocks/AgroLens.BuildingBlocks.Auth/
COPY src/Climate/AgroLens.Climate.Domain/AgroLens.Climate.Domain.csproj \
     src/Climate/AgroLens.Climate.Domain/
COPY src/Climate/AgroLens.Climate.Application/AgroLens.Climate.Application.csproj \
     src/Climate/AgroLens.Climate.Application/
COPY src/Climate/AgroLens.Climate.Infrastructure/AgroLens.Climate.Infrastructure.csproj \
     src/Climate/AgroLens.Climate.Infrastructure/
COPY src/Climate/AgroLens.Climate.Api/AgroLens.Climate.Api.csproj \
     src/Climate/AgroLens.Climate.Api/

RUN dotnet restore src/Climate/AgroLens.Climate.Api/AgroLens.Climate.Api.csproj

COPY src/ src/

RUN dotnet build src/Climate/AgroLens.Climate.Api/AgroLens.Climate.Api.csproj \
    --no-restore \
    --configuration Release

FROM build AS publish

RUN dotnet publish src/Climate/AgroLens.Climate.Api/AgroLens.Climate.Api.csproj \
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

ENTRYPOINT ["dotnet", "AgroLens.Climate.Api.dll"]
