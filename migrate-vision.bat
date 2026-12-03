@echo off
cd /d "%~dp0src\Vision\AgroLens.Vision.Infrastructure"
dotnet ef migrations add InitialVision --context VisionDbContext
pause
