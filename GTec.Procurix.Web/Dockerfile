# 請參閱 https://aka.ms/customizecontainer 了解如何自訂您的偵錯容器，以及 Visual Studio 如何使用此 Dockerfile 來組建您的映像，以加快偵錯速度。

# 此階段用於以快速模式從 VS 執行時 (偵錯設定的預設值)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends poppler-utils fonts-noto-cjk \
    && rm -rf /var/lib/apt/lists/*
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# 此階段是用來組建服務專案
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["GTec.Procurix.Web/GTec.Procurix.Web.csproj", "GTec.Procurix.Web/"]
COPY ["GTec.Application/GTec.Application.csproj", "GTec.Application/"]
COPY ["GTec.Domain/GTec.Domain.csproj", "GTec.Domain/"]
COPY ["GTec.Infrastructure/GTec.Infrastructure.csproj", "GTec.Infrastructure/"]
RUN dotnet restore "./GTec.Procurix.Web/GTec.Procurix.Web.csproj"
COPY . .
WORKDIR "/src/GTec.Procurix.Web"
RUN dotnet build "./GTec.Procurix.Web.csproj" -c $BUILD_CONFIGURATION -o /app/build

# 此階段可用來發佈要複製到最終階段的服務專案
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./GTec.Procurix.Web.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false \
    && test -r /app/publish/OperationManuals/basic/index.md \
    && test -r /app/publish/OperationManuals/projects/index.md \
    && test -r /app/publish/OperationManuals/documents/index.md \
    && test -r /app/publish/OperationManuals/iso/index.md \
    && test -r /app/publish/OperationManuals/assets/index.md

# 此階段用於生產環境，或以一般模式從 VS 執行時 (未使用偵錯設定時的預設值)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "GTec.Procurix.Web.dll"]