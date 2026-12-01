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

RUN dotnet restore "src/Vision/AgroLens.Vision.Worker/AgroLens.Vision.Worker.csproj"

# Copy all source
COPY ["src/Vision/", "src/Vision/"]
COPY ["src/building-blocks/", "src/building-blocks/"]

# Publish
RUN dotnet publish "src/Vision/AgroLens.Vision.Worker/AgroLens.Vision.Worker.csproj" \
    -c Release \
    -o /app/publish \
    --no-restore

# ─── Runtime stage ────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/runtime:10-slim

# Install Tesseract OCR with language packs
RUN apt-get update && apt-get install -y --no-install-recommends \
    tesseract-ocr \
    tesseract-ocr-por \
    tesseract-ocr-eng \
    && rm -rf /var/lib/apt/lists/*

# Create non-root user
RUN useradd -m -u 1001 visionworker

WORKDIR /app

# Copy published application from builder
COPY --from=builder /app/publish .

# Copy YOLO model (read-only)
COPY --chown=visionworker:visionworker --chmod=444 deploy/vision/models/yolov8n.onnx /app/models/yolov8n.onnx

# Switch to non-root user
USER visionworker

# Expose health check endpoint (not strictly necessary for a background service,
# but useful for monitoring and compose healthcheck verification)
HEALTHCHECK --interval=30s --timeout=5s --retries=3 --start-period=10s \
    CMD ["dotnet", "/app/AgroLens.Vision.Worker.dll", "--health-check"] || exit 1

ENTRYPOINT ["dotnet", "AgroLens.Vision.Worker.dll"]
