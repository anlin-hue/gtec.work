# ==============================================================================
# Google Cloud Run 部署腳本 (PowerShell) - 正式區 / 瀏覽器列印版
# ==============================================================================

# --- 步驟 1: 設定專案變數 ---
$PROJECT     = "gtec-platform"
$REGION      = "asia-east1"
$SERVICE     = "gtec-procurix-web"
$REGISTRY    = "gcr.io"
$SERVICE_URL = "https://intranet.gtecsi.com.tw"
$OPENAI_SECRET   = "OPENAI_API_KEY"
$DEEPSEEK_SECRET = "DEEPSEEK_API_KEY"
$GEMINI_SECRET   = "GEMINI_API_KEY"


# 一律以目前執行的部署腳本回推 Repository 根目錄，避免誤部署舊版資料夾。
$SCRIPT_DIR       = Split-Path -Parent $MyInvocation.MyCommand.Path
$SRC              = Split-Path -Parent $SCRIPT_DIR
$WEB_ROOT         = Join-Path $SRC "GTec.Procurix.Web"
$DOCKERFILE_PATH  = Join-Path $WEB_ROOT "Dockerfile"
$SOLUTION_PATH    = Join-Path $SRC "GTec.Procurix.slnx"
$WEB_PROJECT_PATH = Join-Path $WEB_ROOT "GTec.Procurix.Web.csproj"

# Cloud Run 必須隨映像帶入的操作文件。
$REQUIRED_MANUAL_FILES = @(
    "GTec.Procurix.Web\OperationManuals\basic\index.md",
    "GTec.Procurix.Web\OperationManuals\projects\index.md",
    "GTec.Procurix.Web\OperationManuals\documents\index.md",
    "GTec.Procurix.Web\OperationManuals\iso\index.md",
    "GTec.Procurix.Web\OperationManuals\assets\index.md"
)

$ErrorActionPreference = "Continue"

function Stop-Deployment {
    param([Parameter(Mandatory = $true)][string]$Message)
    Write-Host "`n[錯誤] $Message" -ForegroundColor Red
    exit 1
}


Write-Host "=== GTec Procurix Cloud Run：正式區 ===" -ForegroundColor Magenta
Write-Host "Service：$SERVICE" -ForegroundColor Magenta
Write-Host "URL：$SERVICE_URL" -ForegroundColor DarkGray

# --- 步驟 1.1: 驗證部署來源 ---
Write-Host "--- 步驟 1.1: 正在驗證部署來源 ---" -ForegroundColor Cyan

if (-not (Test-Path $SOLUTION_PATH)) {
    Stop-Deployment "找不到 Solution：$SOLUTION_PATH"
}

if (-not (Test-Path $WEB_PROJECT_PATH)) {
    Stop-Deployment "找不到 Web 專案：$WEB_PROJECT_PATH"
}

if (-not (Test-Path $DOCKERFILE_PATH)) {
    Stop-Deployment "找不到 Dockerfile：$DOCKERFILE_PATH"
}

foreach ($relativePath in $REQUIRED_MANUAL_FILES) {
    $manualPath = Join-Path $SRC $relativePath
    if (-not (Test-Path $manualPath)) {
        Stop-Deployment "找不到操作文件來源檔案：$manualPath"
    }
}

Write-Host "專案來源：$SRC" -ForegroundColor DarkGray
Write-Host "Solution：$SOLUTION_PATH" -ForegroundColor DarkGray
Write-Host "Web 專案：$WEB_PROJECT_PATH" -ForegroundColor DarkGray
Write-Host "Dockerfile：$DOCKERFILE_PATH" -ForegroundColor DarkGray

# --- 步驟 2: 設定 gcloud 與 Docker 認證 ---
Write-Host "`n--- 步驟 2: 正在設定 gcloud 環境 ($PROJECT) ---" -ForegroundColor Yellow

gcloud config set project $PROJECT 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "無法設定 Google Cloud 專案：$PROJECT"
}

gcloud auth configure-docker $REGISTRY --quiet 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "無法設定 Docker Registry 認證：$REGISTRY"
}

# --- 步驟 2.1: 驗證 AI Secret Manager 設定 ---
Write-Host "`n--- 步驟 2.1: 正在驗證 AI Secret Manager ---" -ForegroundColor Yellow

foreach ($secretName in @($OPENAI_SECRET, $DEEPSEEK_SECRET, $GEMINI_SECRET)) {
    gcloud secrets describe $secretName --project $PROJECT --format="value(name)" 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { Stop-Deployment "找不到 Secret Manager：$secretName。" }
    $latestState = gcloud secrets versions describe latest --secret $secretName --project $PROJECT --format="value(state)" 2>$null
    if ($LASTEXITCODE -ne 0 -or $latestState.Trim() -ne "ENABLED") { Stop-Deployment "Secret Manager $secretName 的 latest 版本不存在或未啟用。" }
    Write-Host "[成功] Secret Manager 已就緒：${secretName}:latest" -ForegroundColor Green
}

# --- 步驟 3: 動態產生映像標籤 ---
$TAG = Get-Date -Format "yyyyMMdd-HHmmss"
$LOCAL_IMAGE_NAME = "${SERVICE}:${TAG}"
$REMOTE_IMAGE_URI = "$REGISTRY/$PROJECT/${SERVICE}:${TAG}"

Write-Host "本機映像：$LOCAL_IMAGE_NAME" -ForegroundColor DarkGray
Write-Host "遠端映像：$REMOTE_IMAGE_URI" -ForegroundColor DarkGray

# --- 步驟 4: 本機 Docker 編譯 ---
Write-Host "`n--- 步驟 4: 正在進行本地編譯 (Context: $SRC) ---" -ForegroundColor Cyan

Push-Location $SRC
try {
    # 使用 Docker Build Cache；程式碼異動時仍會自動重建受影響的層。
    docker build -t $LOCAL_IMAGE_NAME -f $DOCKERFILE_PATH .
    $buildResult = $LASTEXITCODE
}
finally {
    Pop-Location
}

if ($buildResult -ne 0) {
    Stop-Deployment "本機 Docker 編譯失敗；請確認 Docker Desktop 正在執行，並檢查上方建置訊息。"
}

# --- 步驟 4.1: 驗證操作文件已進入映像 ---
Write-Host "`n--- 步驟 4.1: 正在驗證操作文件是否已進入容器映像 ---" -ForegroundColor Cyan
$manualImageCheck = "test -r /app/OperationManuals/basic/index.md && test -r /app/OperationManuals/projects/index.md && test -r /app/OperationManuals/documents/index.md && test -r /app/OperationManuals/iso/index.md && test -r /app/OperationManuals/assets/index.md"
docker run --rm --entrypoint sh $LOCAL_IMAGE_NAME -c "$manualImageCheck"

if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "容器映像缺少操作文件，已停止推送與部署。"
}

Write-Host "[成功] 操作文件已包含在容器映像內。" -ForegroundColor Green

# 399 起已改用 Razor 預覽 + 瀏覽器列印，不再安裝或驗證 Chrome/Chromium。

# --- 步驟 5: 推送映像至 Google Container Registry ---
Write-Host "`n--- 步驟 5: 正在推送映像至 $REGISTRY ---" -ForegroundColor Yellow

docker tag $LOCAL_IMAGE_NAME $REMOTE_IMAGE_URI
if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Docker 映像標記失敗。"
}

docker push $REMOTE_IMAGE_URI
if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Docker 映像推送失敗。"
}


# --- 步驟 6: 部署至 Cloud Run 正式區 ---
Write-Host "`n--- 步驟 6: 正在部署至 Cloud Run ---" -ForegroundColor Cyan
Write-Host "服務：$SERVICE" -ForegroundColor DarkGray
Write-Host "區域：$REGION" -ForegroundColor DarkGray
Write-Host "映像：$REMOTE_IMAGE_URI" -ForegroundColor DarkGray

gcloud run deploy $SERVICE `
  --image $REMOTE_IMAGE_URI `
  --region $REGION `
  --allow-unauthenticated `
  --port 8080 `
  --memory 1Gi `
  --cpu 1 `
  --concurrency 20 `
  --timeout 120 `
  --update-env-vars "ASPNETCORE_ENVIRONMENT=Production" `
  --update-secrets "OpenAI__ApiKey=${OPENAI_SECRET}:latest,DeepSeek__ApiKey=${DEEPSEEK_SECRET}:latest,Gemini__ApiKey=${GEMINI_SECRET}:latest" `
  --remove-env-vars "GTEC_PDF_BROWSER_PATH" `
  --quiet

if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Cloud Run 部署失敗。"
}

# --- 步驟 6.1: 驗證 Cloud Run 實際部署映像 ---
Write-Host "`n--- 步驟 6.1: 正在確認 Cloud Run 實際部署映像 ---" -ForegroundColor Cyan
$DEPLOYED_IMAGE = gcloud run services describe $SERVICE `
    --region $REGION `
    --format="value(spec.template.spec.containers[0].image)"

if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($DEPLOYED_IMAGE)) {
    Stop-Deployment "部署已完成，但無法讀取 Cloud Run 實際映像資訊。"
}

$DEPLOYED_IMAGE = $DEPLOYED_IMAGE.Trim()
Write-Host "本次預期映像：$REMOTE_IMAGE_URI" -ForegroundColor DarkGray
Write-Host "Cloud Run 映像：$DEPLOYED_IMAGE" -ForegroundColor DarkGray

if ($DEPLOYED_IMAGE -ne $REMOTE_IMAGE_URI) {
    Write-Host "[警告] Cloud Run 回報的實際映像與本次推送 URI 不完全相同；請確認服務修訂版本。" -ForegroundColor Yellow
}

Write-Host "`n[成功] 部署流程已全數完成！" -ForegroundColor Cyan
Write-Host "服務網址：$SERVICE_URL" -ForegroundColor White
