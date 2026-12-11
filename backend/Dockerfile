# Contesto di build: la cartella /backend
#   docker build -t casa-api ./backend

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore separato per sfruttare la cache dei layer
COPY Casa.sln Directory.Build.props ./
COPY src/Casa.Domain/Casa.Domain.csproj src/Casa.Domain/
COPY src/Casa.Infrastructure/Casa.Infrastructure.csproj src/Casa.Infrastructure/
COPY src/Casa.Api/Casa.Api.csproj src/Casa.Api/
RUN dotnet restore src/Casa.Api/Casa.Api.csproj -r linux-x64 -p:PublishReadyToRun=true

COPY src/ src/
# Versione dell'immagine (docs/versioning.md): senza questi argomenti vale 0.0.0+dev.
ARG VERSIONE
ARG METADATI_VERSIONE
RUN dotnet publish src/Casa.Api/Casa.Api.csproj \
    -c Release \
    -r linux-x64 \
    --self-contained false \
    --no-restore \
    -p:PublishReadyToRun=true \
    ${VERSIONE:+-p:VersionPrefix=$VERSIONE} \
    ${METADATI_VERSIONE:+-p:VersionMetadata=$METADATI_VERSIONE} \
    -o /app/publish

# Variante "extra": include tzdata, necessario per il fuso Europe/Rome (Calendario.OggiItalia).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final
WORKDIR /app
# Cloud Run inoltra le richieste sulla porta 8080 (default delle immagini aspnet).
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Casa.Api.dll"]
