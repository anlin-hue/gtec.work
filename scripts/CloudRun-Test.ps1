# ==============================================================================
# GTec Procurix - Google Cloud Run Deployment
# Test Environment / Browser Print Version
# Windows PowerShell 5.1 Compatible
# ==============================================================================

# ------------------------------------------------------------------------------
# Step 1: Project settings
# ------------------------------------------------------------------------------

$PROJECT     = "gtec-platform"
$REGION      = "asia-east1"
$SERVICE     = "test-procurix-web"
$REGISTRY    = "gcr.io"
$SERVICE_URL = "https://test-procurix-web-82480500079.asia-east1.run.app"

$OPENAI_SECRET   = "OPENAI_API_KEY"
$DEEPSEEK_SECRET = "DEEPSEEK_API_KEY"
$GEMINI_SECRET   = "GEMINI_API_KEY"

# Resolve repository root from this script location.
$SCRIPT_DIR       = Split-Path -Parent $MyInvocation.MyCommand.Path
$SRC              = Split-Path -Parent $SCRIPT_DIR
$WEB_ROOT         = Join-Path $SRC "GTec.Procurix.Web"
$DOCKERFILE_PATH  = Join-Path $WEB_ROOT "Dockerfile"
$SOLUTION_PATH    = Join-Path $SRC "GTec.Procurix.slnx"
$WEB_PROJECT_PATH = Join-Path $WEB_ROOT "GTec.Procurix.Web.csproj"

# Operation manuals that must exist in the deployed container image.
$REQUIRED_MANUAL_FILES = @(
    "GTec.Procurix.Web\OperationManuals\basic\index.md",
    "GTec.Procurix.Web\OperationManuals\projects\index.md",
    "GTec.Procurix.Web\OperationManuals\documents\index.md",
    "GTec.Procurix.Web\OperationManuals\iso\index.md",
    "GTec.Procurix.Web\OperationManuals\assets\index.md"
)

$ErrorActionPreference = "Continue"

# ------------------------------------------------------------------------------
# Helper
# ------------------------------------------------------------------------------

function Stop-Deployment {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Message
    )

    Write-Host ""
    Write-Host "[ERROR] $Message" -ForegroundColor Red
    exit 1
}

# ------------------------------------------------------------------------------
# Header
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "============================================================" -ForegroundColor Magenta
Write-Host "GTec Procurix Cloud Run - TEST" -ForegroundColor Magenta
Write-Host "============================================================" -ForegroundColor Magenta
Write-Host "Service : $SERVICE" -ForegroundColor Magenta
Write-Host "URL     : $SERVICE_URL" -ForegroundColor DarkGray
Write-Host ""

# ------------------------------------------------------------------------------
# Step 1.1: Validate deployment source
# ------------------------------------------------------------------------------

Write-Host "--- Step 1.1: Validate deployment source ---" -ForegroundColor Cyan

if (-not (Test-Path $SOLUTION_PATH)) {
    Stop-Deployment "Solution not found: $SOLUTION_PATH"
}

if (-not (Test-Path $WEB_PROJECT_PATH)) {
    Stop-Deployment "Web project not found: $WEB_PROJECT_PATH"
}

if (-not (Test-Path $DOCKERFILE_PATH)) {
    Stop-Deployment "Dockerfile not found: $DOCKERFILE_PATH"
}

foreach ($relativePath in $REQUIRED_MANUAL_FILES) {

    $manualPath = Join-Path $SRC $relativePath

    if (-not (Test-Path $manualPath)) {
        Stop-Deployment "Operation manual file not found: $manualPath"
    }
}

Write-Host "Repository : $SRC" -ForegroundColor DarkGray
Write-Host "Solution   : $SOLUTION_PATH" -ForegroundColor DarkGray
Write-Host "Web Project: $WEB_PROJECT_PATH" -ForegroundColor DarkGray
Write-Host "Dockerfile : $DOCKERFILE_PATH" -ForegroundColor DarkGray

# ------------------------------------------------------------------------------
# Step 2: Configure gcloud and Docker authentication
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "--- Step 2: Configure gcloud environment ---" -ForegroundColor Yellow

gcloud config set project $PROJECT 2>&1 | Out-Null

if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Unable to set Google Cloud project: $PROJECT"
}

gcloud auth configure-docker $REGISTRY --quiet 2>&1 | Out-Null

if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Unable to configure Docker Registry authentication: $REGISTRY"
}

# ------------------------------------------------------------------------------
# Step 2.1: Validate AI secrets
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "--- Step 2.1: Validate Secret Manager ---" -ForegroundColor Yellow

$SECRET_NAMES = @(
    $OPENAI_SECRET,
    $DEEPSEEK_SECRET,
    $GEMINI_SECRET
)

foreach ($secretName in $SECRET_NAMES) {

    gcloud secrets describe $secretName `
        --project $PROJECT `
        --format="value(name)" `
        2>&1 | Out-Null

    if ($LASTEXITCODE -ne 0) {
        Stop-Deployment "Secret not found: $secretName"
    }

    $latestState = gcloud secrets versions describe latest `
        --secret $secretName `
        --project $PROJECT `
        --format="value(state)" `
        2>$null

    if ($LASTEXITCODE -ne 0) {
        Stop-Deployment "Unable to read latest version of secret: $secretName"
    }

    $latestStateText = [string]$latestState
    $latestStateText = $latestStateText.Trim()

    if ($latestStateText -ne "ENABLED") {
        Stop-Deployment "Latest secret version is not enabled: $secretName"
    }

    Write-Host "[OK] ${secretName}:latest" -ForegroundColor Green
}

# ------------------------------------------------------------------------------
# Step 3: Generate image tag
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "--- Step 3: Generate image tag ---" -ForegroundColor Cyan

$TAG = Get-Date -Format "yyyyMMdd-HHmmss"

$LOCAL_IMAGE_NAME = "${SERVICE}:${TAG}"
$REMOTE_IMAGE_URI = "${REGISTRY}/${PROJECT}/${SERVICE}:${TAG}"

Write-Host "Local Image : $LOCAL_IMAGE_NAME" -ForegroundColor DarkGray
Write-Host "Remote Image: $REMOTE_IMAGE_URI" -ForegroundColor DarkGray

# ------------------------------------------------------------------------------
# Step 4: Docker build
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "--- Step 4: Build Docker image ---" -ForegroundColor Cyan
Write-Host "Build Context: $SRC" -ForegroundColor DarkGray

$buildResult = 1

Push-Location $SRC

try {

    docker build `
        -t $LOCAL_IMAGE_NAME `
        -f $DOCKERFILE_PATH `
        .

    $buildResult = $LASTEXITCODE
}
finally {

    Pop-Location
}

if ($buildResult -ne 0) {
    Stop-Deployment "Docker build failed. Check Docker Desktop and build output."
}

Write-Host "[OK] Docker image built successfully." -ForegroundColor Green

# ------------------------------------------------------------------------------
# Step 4.1: Validate operation manuals inside image
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "--- Step 4.1: Validate operation manuals in image ---" -ForegroundColor Cyan

$manualImageCheck = @'
test -r /app/OperationManuals/basic/index.md &&
test -r /app/OperationManuals/projects/index.md &&
test -r /app/OperationManuals/documents/index.md &&
test -r /app/OperationManuals/iso/index.md &&
test -r /app/OperationManuals/assets/index.md
'@

docker run `
    --rm `
    --entrypoint sh `
    $LOCAL_IMAGE_NAME `
    -c $manualImageCheck

if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Operation manuals are missing from the container image."
}

Write-Host "[OK] Operation manuals are present in the container image." -ForegroundColor Green

# Version 399 and later use Razor preview plus browser printing.
# Chrome and Chromium are no longer required.

# ------------------------------------------------------------------------------
# Step 5: Push image to Google Container Registry
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "--- Step 5: Push Docker image ---" -ForegroundColor Yellow

docker tag `
    $LOCAL_IMAGE_NAME `
    $REMOTE_IMAGE_URI

if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Docker tag failed."
}

docker push $REMOTE_IMAGE_URI

if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Docker push failed."
}

Write-Host "[OK] Docker image pushed successfully." -ForegroundColor Green

# ------------------------------------------------------------------------------
# Step 6: Deploy to Cloud Run TEST
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "--- Step 6: Deploy to Cloud Run TEST ---" -ForegroundColor Cyan
Write-Host "Service: $SERVICE" -ForegroundColor DarkGray
Write-Host "Region : $REGION" -ForegroundColor DarkGray
Write-Host "Image  : $REMOTE_IMAGE_URI" -ForegroundColor DarkGray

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
    Stop-Deployment "Cloud Run deployment failed."
}

# ------------------------------------------------------------------------------
# Step 6.1: Verify deployed image
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "--- Step 6.1: Verify deployed Cloud Run image ---" -ForegroundColor Cyan

$DEPLOYED_IMAGE = gcloud run services describe $SERVICE `
    --region $REGION `
    --format="value(spec.template.spec.containers[0].image)"

if ($LASTEXITCODE -ne 0) {
    Stop-Deployment "Unable to read deployed Cloud Run image."
}

if ([string]::IsNullOrWhiteSpace([string]$DEPLOYED_IMAGE)) {
    Stop-Deployment "Cloud Run returned an empty deployed image value."
}

$DEPLOYED_IMAGE = ([string]$DEPLOYED_IMAGE).Trim()

Write-Host "Expected Image: $REMOTE_IMAGE_URI" -ForegroundColor DarkGray
Write-Host "Deployed Image: $DEPLOYED_IMAGE" -ForegroundColor DarkGray

if ($DEPLOYED_IMAGE -ne $REMOTE_IMAGE_URI) {

    Write-Host ""
    Write-Host "[WARNING] Cloud Run image URI differs from the pushed URI." -ForegroundColor Yellow
    Write-Host "Check the active Cloud Run revision if necessary." -ForegroundColor Yellow
}
else {

    Write-Host "[OK] Cloud Run is using the expected image." -ForegroundColor Green
}

# ------------------------------------------------------------------------------
# Complete
# ------------------------------------------------------------------------------

Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "[SUCCESS] Cloud Run TEST deployment completed." -ForegroundColor Cyan
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host "Service: $SERVICE" -ForegroundColor White
Write-Host "URL    : $SERVICE_URL" -ForegroundColor White
Write-Host ""