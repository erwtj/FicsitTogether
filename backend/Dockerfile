# Build context must be the monorepo root:
#   docker build -f backend/Dockerfile .

# ── Stage 1: build ────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS builder

WORKDIR /workspace/backend

# Copy project files first for layer caching
COPY backend/global.json backend/Directory.Build.props backend/Directory.Packages.props ./
COPY backend/src/FicsitTogether.DtoLib/FicsitTogether.DtoLib.csproj     ./src/FicsitTogether.DtoLib/
COPY backend/src/FicsitTogether.Core/FicsitTogether.Core.csproj         ./src/FicsitTogether.Core/
COPY backend/src/FicsitTogether.Database/FicsitTogether.Database.csproj ./src/FicsitTogether.Database/
COPY backend/src/FicsitTogether.Api/FicsitTogether.Api.csproj           ./src/FicsitTogether.Api/
RUN dotnet restore src/FicsitTogether.Api

# The game data is compiled into the Core project
COPY ficlib/      /workspace/ficlib/
COPY backend/src/ ./src/
RUN dotnet publish src/FicsitTogether.Api --no-restore --configuration Release --output /app

# ── Stage 2: lean runtime image ───────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# With HTTPS=true, cert.pem and cert.key have to be mounted in this directory
WORKDIR /app/backend
COPY --from=builder /app .

# API_PORT decides the port, without this there is a warning about the default one of the image
ENV ASPNETCORE_HTTP_PORTS=
EXPOSE 3000

CMD ["dotnet", "FicsitTogether.Api.dll"]
