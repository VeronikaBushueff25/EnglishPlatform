# Сборка из корня репозитория: docker build -f src/Host/EnglishPlatform.Host/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Сначала только проекты, чтобы restore кешировался отдельно от исходников.
COPY global.json Directory.Build.props Directory.Packages.props EnglishPlatform.slnx ./
COPY src/ src/
RUN find src -type f ! -name '*.csproj' -delete && dotnet restore src/Host/EnglishPlatform.Host/EnglishPlatform.Host.csproj

COPY src/ src/
RUN dotnet publish src/Host/EnglishPlatform.Host/EnglishPlatform.Host.csproj \
    -c Release -o /app --no-restore -p:OpenApiGenerateDocuments=false

# Озвучка: Piper 2023.11.14-2 (MIT) и два голоса — британский en_GB-cori-medium (CC BY 4.0, Cori Samuel / Hi-Fi TTS)
# и американский en_US-ljspeech-medium (LJ Speech, общественное достояние). Отдельный этап: скачивается один раз и кешируется.
FROM debian:bookworm-slim AS piper
RUN apt-get update && apt-get install -y --no-install-recommends curl ca-certificates && rm -rf /var/lib/apt/lists/*
WORKDIR /opt
RUN curl -fsSL https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_linux_x86_64.tar.gz | tar -xz \
    && mkdir -p /opt/piper/voices && cd /opt/piper/voices \
    && for v in en/en_GB/cori/medium/en_GB-cori-medium en/en_US/ljspeech/medium/en_US-ljspeech-medium; do \
         curl -fsSL -O "https://huggingface.co/rhasspy/piper-voices/resolve/main/$v.onnx" \
         && curl -fsSL -O "https://huggingface.co/rhasspy/piper-voices/resolve/main/$v.onnx.json"; \
       done

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    Speech__PiperPath=/opt/piper/piper \
    Speech__VoicesDir=/opt/piper/voices \
    Speech__CacheDir=/data/speech
EXPOSE 8080
COPY --from=piper /opt/piper /opt/piper
COPY --from=build /app .
# Готовые озвучки лежат в томе (см. docker-compose): при обновлении сайта они сохраняются.
RUN mkdir -p /data/speech && chown -R app /data/speech
USER app
ENTRYPOINT ["dotnet", "EnglishPlatform.Host.dll"]
