# Yönetim paneli ve API tek bir kapsayıcıda çalışır: panel derlemesi backend'in
# wwwroot'una kopyalanıp derlemeye gömülür, aynı köken üzerinden servis edilir.
# Ayrı bir statik site barındırmaya, CORS ayarına ve ikinci bir servise gerek kalmaz.

# --- 1. Panel derlemesi ---------------------------------------------------------------
FROM node:22-alpine AS web

WORKDIR /web

# package dosyaları önce kopyalanır: kaynak değişince npm ci katmanı yeniden çalışmasın.
COPY web/package.json web/package-lock.json ./
RUN npm ci

COPY web/ ./

# Panel derlemesi backend sözleşmesinden üretilmiş tipleri kullanır; bu adım yalnızca
# tsc + vite çalıştırır, backend'e ihtiyaç duymaz (api-schema.ts depoya işlenmiştir).
RUN npm run build

# --- 2. Backend yayımı ----------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:9.0-alpine AS build

WORKDIR /src

# Merkezî paket sürümleri ve ortak derleme ayarları önce gelir. Çözüm dosyası kopyalanmaz:
# test projelerine de referans verir, onlar imajda yok.
COPY backend/Directory.Build.props backend/Directory.Packages.props ./
COPY backend/src/ ./src/

# Panel çıktısı derlemeye gömülecek yere konur.
COPY --from=web /web/dist/ ./src/AiTaskNotifier.Api/wwwroot/

# Testler CI'da çalışıyor; imaj derlemesinde tekrar edilmez.
RUN dotnet publish src/AiTaskNotifier.Api/AiTaskNotifier.Api.csproj \
        -c Release \
        -o /app \
        -p:GenerateDocumentationFile=false \
        -p:DebugType=none

# --- 3. Çalışma zamanı ----------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime

WORKDIR /app

# Kök olmayan kullanıcı: kapsayıcıdan kaçış olsa bile yazma yetkisi dar kalsın.
RUN adduser --disabled-password --no-create-home --uid 10001 atn \
    && mkdir -p /app/logs \
    && chown -R atn:atn /app

COPY --from=build --chown=atn:atn /app ./

USER atn

ENV DOTNET_RUNNING_IN_CONTAINER=true \
    ASPNETCORE_ENVIRONMENT=Production \
    Persistence__Provider=Postgres \
    Hosting__UseForwardedHeaders=true

EXPOSE 8080

# Barındırma platformu dinlenecek portu PORT ile bildirir; sabit yazılamaz. appsettings.json
# içindeki "Urls" localhost'a bağlıdır ve kapsayıcı dışından erişilemez, bu yüzden burada
# 0.0.0.0 ile geçersiz kılınıyor.
ENTRYPOINT ["/bin/sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet AiTaskNotifier.Api.dll"]
