@echo off
setlocal
chcp 65001 >nul
set "PM=%~dp0.."
set "LOG=%PM%\newman.log"
set "ENVF=%PM%\AgroLens.postman_environment.json"
set "RUNENV=%PM%\newman-env.log"

if "%ALICE_TOKEN%"=="" (
  echo ALICE_TOKEN nao definido>"%LOG%"
  exit /b 1
)
if "%BOB_TOKEN%"=="" (
  echo BOB_TOKEN nao definido>"%LOG%"
  exit /b 1
)

echo # newman auth>"%LOG%"
call npx --yes newman run "%PM%\auth.postman_collection.json" -e "%ENVF%" --working-dir "%PM%" --folder "1. Discovery OIDC" --folder "2. Token client_credentials (agrolens-cli)" --folder "3. GET /me sem token" --folder "4. GET /me com cli_token" --folder "6. GET /me com alice_token" --folder "7. GET /me com bob_token" --env-var "alice_token=%ALICE_TOKEN%" --env-var "bob_token=%BOB_TOKEN%" --export-environment "%RUNENV%" --reporters cli >>"%LOG%" 2>&1

echo # newman gateway>>"%LOG%"
call npx --yes newman run "%PM%\gateway.postman_collection.json" -e "%RUNENV%" --working-dir "%PM%" --reporters cli >>"%LOG%" 2>&1

echo # newman images>>"%LOG%"
call npx --yes newman run "%PM%\images.postman_collection.json" -e "%RUNENV%" --working-dir "%PM%" --folder "Autorização" --folder "Upload (bob)" --folder "Consulta (alice)" --folder "Consulta (bob, A1)" --folder "Direto no serviço (5001)" --folder "Pipeline de análise E2E (task 06)" --timeout-request 30000 --timeout-script 150000 --reporters cli >>"%LOG%" 2>&1

echo # newman climate>>"%LOG%"
call npx --yes newman run "%PM%\climate.postman_collection.json" -e "%RUNENV%" --working-dir "%PM%" --folder "Autorização" --folder "Consulta (alice)" --folder "Direto no serviço (5002)" --reporters cli >>"%LOG%" 2>&1

echo # newman vision>>"%LOG%"
call npx --yes newman run "%PM%\vision.postman_collection.json" -e "%RUNENV%" --working-dir "%PM%" --folder "Direto no serviço (5004)" --reporters cli >>"%LOG%" 2>&1

del "%RUNENV%" 2>nul
endlocal
