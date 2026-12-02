# ─── Multi-stage build: SDK builder stage ────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS builder

WORKDIR /src

# Copy sln and project files for the entire repository structure
COPY ["AgroLens.slnx", "./"]
COPY ["Directory.Build.props", "./"]

COPY ["src/Vision/AgroLens.Vision.Worker/AgroLens.Vision.Worker.csproj", \
      "src/Vision/AgroLens.Vision.Worker/"]
COPY ["src/Vision/AgroLens.Vision.Application/AgroLens.Vision.Application.csproj", \
      "src/Vision/AgroLens.Vision.Application/"]
COPY ["src/Vision/AgroLens.Vision.Domain/AgroLens.Vision.Domain.csproj", \
      "src/Vision/AgroLens.Vision.Domain/"]
COPY ["src/Vision/AgroLens.Vision.Infrastructure/AgroLens.Vision.Infrastructure.csproj", \
      "src/Vision/AgroLens.Vision.Infrastructure/"]

COPY ["src/building-blocks/AgroLens.BuildingBlocks.Contracts/AgroLens.BuildingBlocks.Contracts.csproj", \
      "src/building-blocks/AgroLens.BuildingBlocks.Contracts/"]
COPY ["src/building-blocks/AgroLens.BuildingBlocks.Messaging/AgroLens.BuildingBlocks.Messaging.csproj", \
      "src/building-blocks/AgroLens.BuildingBlocks.Messaging/"]
COPY ["src/building-blocks/AgroLens.BuildingBlocks.Messaging.RabbitMq/AgroLens.BuildingBlocks.Messaging.RabbitMq.csproj", \
      "src/building-blocks/AgroLens.BuildingBlocks.Messaging.RabbitMq/"]
COPY ["src/building-blocks/AgroLens.BuildingBlocks.Auth/AgroLens.BuildingBlocks.Auth.csproj", \
      "src/building-blocks/AgroLens.BuildingBlocks.Auth/"]

COPY ["tests/vision/AgroLens.Vision.Smoke/AgroLens.Vision.Smoke.csproj", \
      "tests/vision/AgroLens.Vision.Smoke/"]

RUN dotnet restore "src/Vision/AgroLens.Vision.Worker/AgroLens.Vision.Worker.csproj" \
 && dotnet restore "tests/vision/AgroLens.Vision.Smoke/AgroLens.Vision.Smoke.csproj"

# Copy all source
COPY ["src/Vision/", "src/Vision/"]
COPY ["src/building-blocks/", "src/building-blocks/"]
COPY ["tests/vision/AgroLens.Vision.Smoke/", "tests/vision/AgroLens.Vision.Smoke/"]

# Publish
RUN dotnet publish "src/Vision/AgroLens.Vision.Worker/AgroLens.Vision.Worker.csproj" \
    -c Release \
    -o /app/publish \
    --no-restore

RUN dotnet publish "tests/vision/AgroLens.Vision.Smoke/AgroLens.Vision.Smoke.csproj" \
    -c Release \
    -o /app/smoke \
    --no-restore

# ─── Runtime base: shared by the smoke and worker images ─────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# Install Tesseract OCR with language packs; wget serves the compose healthcheck
RUN apt-get update && apt-get install -y --no-install-recommends \
    tesseract-ocr \
    tesseract-ocr-por \
    tesseract-ocr-eng \
    wget \
    && rm -rf /var/lib/apt/lists/*

# Create non-root user
RUN useradd -m -u 1001 visionworker

WORKDIR /app

# --chmod on COPY also applies to directories it creates, so the models directory is created first with execute permission
RUN install -d -m 0755 -o visionworker -g visionworker /app/models

# Copy YOLO model (read-only)
COPY --chown=visionworker:visionworker --chmod=444 deploy/vision/models/yolov8n.onnx /app/models/yolov8n.onnx

# ─── Smoke stage: runs the analysis engine without RabbitMQ ──────────────────
# Build with --target smoke. Fixtures are copied into the image, not mounted.
FROM runtime AS smoke

WORKDIR /smoke

COPY --from=builder /app/smoke .
COPY tests/fixtures/ fixtures/

USER visionworker

ENTRYPOINT ["dotnet", "AgroLens.Vision.Smoke.dll"]

# ─── Worker stage (default target) ────────────────────────────────────────────
FROM runtime AS worker

WORKDIR /app

# Copy published application from builder
COPY --from=builder /app/publish .

# Switch to non-root user
USER visionworker

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --retries=3 --start-period=20s \
    CMD wget --quiet --tries=1 --spider http://localhost:8080/health/ready || exit 1

ENTRYPOINT ["dotnet", "AgroLens.Vision.Worker.dll"]
