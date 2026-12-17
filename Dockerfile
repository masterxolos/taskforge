# syntax=docker/dockerfile:1
# ---- Build stage ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore katmanı bağımlılık dosyalarından önbelleklenir
COPY backend/src/TaskForge.Api/TaskForge.Api.csproj TaskForge.Api/
RUN dotnet restore TaskForge.Api/TaskForge.Api.csproj

COPY backend/src/TaskForge.Api/ TaskForge.Api/
RUN dotnet publish TaskForge.Api/TaskForge.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

# ---- Runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# SQLite veritabanı volume üzerine mount edilir (kalıcılık)
ENV ASPNETCORE_URLS=http://+:5080 \
    ConnectionStrings__Default=Data\ Source=/data/taskforge.db \
    Jwt__KeyFile=/data/jwt.key \
    DOTNET_EnableDiagnostics=0
VOLUME ["/data"]
EXPOSE 5080

ENTRYPOINT ["dotnet", "TaskForge.Api.dll"]