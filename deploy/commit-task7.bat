@echo off
cd c:\Documents\Repositorios\sistemas-distribuidos

git add src/Images/AgroLens.Images.Domain/Images/Detection.cs
git add src/Images/AgroLens.Images.Domain/Images/OcrResult.cs
git add src/Images/AgroLens.Images.Domain/Images/Image.cs
git add src/Images/AgroLens.Images.Application/EventHandlers/ImageProcessingStartedHandler.cs
git add src/Images/AgroLens.Images.Application/EventHandlers/ImageAnalyzedHandler.cs
git add src/Images/AgroLens.Images.Application/EventHandlers/ImageAnalysisFailedHandler.cs
git add src/Images/AgroLens.Images.Application/UseCases/DTOs/ImageDto.cs
git add src/Images/AgroLens.Images.Application/UseCases/DTOs/DetectionDto.cs
git add src/Images/AgroLens.Images.Application/UseCases/DTOs/OcrResultDto.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/ImageDetectionEntity.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/ImageOcrResultEntity.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/InboxMessageEntity.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/Configurations/ImageDetectionEntityConfiguration.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/Configurations/ImageOcrResultEntityConfiguration.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/Configurations/InboxMessageEntityConfiguration.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/Configurations/ImageConfiguration.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/ImagesDbContext.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/ImageRepository.cs
git add src/Images/AgroLens.Images.Infrastructure/Data/Migrations/20261230000001_AddVisionAnalysisResults.cs
git add src/Images/AgroLens.Images.Infrastructure/Inbox/ImagesInboxStore.cs
git add src/Images/AgroLens.Images.Infrastructure/Messaging/VisionResultConsumer.cs
git add src/Images/AgroLens.Images.Infrastructure/DependencyInjection/ServiceCollectionExtensions.cs
git add tests/images/AgroLens.Images.Domain.UnitTests/ImageTests.cs
git add tests/images/AgroLens.Images.Domain.UnitTests/ImageAnalysisIdempotenceTests.cs

git commit -m "feat(images): consome resultados da analise e atualiza estado"
