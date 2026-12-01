@echo off
setlocal
set "TARGET=%~dp0..\files\large-11mb.jpg"
if exist "%TARGET%" del "%TARGET%"
fsutil file createnew "%TARGET%" 11534336 >nul
if errorlevel 1 (
  echo Falha ao criar o arquivo
  exit /b 1
)
powershell -NoProfile -Command "$f=[IO.File]::OpenWrite('%TARGET%'); $f.Write([byte[]](0xFF,0xD8,0xFF,0xE0),0,4); $f.Close()"
echo Gerado: %TARGET%
endlocal
