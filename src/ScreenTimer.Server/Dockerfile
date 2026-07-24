# Build context is the repository root (see deploy/docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first (better layer caching) — copy only the csproj files the server needs.
COPY src/ScreenTimer.Core/ScreenTimer.Core.csproj src/ScreenTimer.Core/
COPY src/ScreenTimer.Contracts/ScreenTimer.Contracts.csproj src/ScreenTimer.Contracts/
COPY src/ScreenTimer.Server/ScreenTimer.Server.csproj src/ScreenTimer.Server/
RUN dotnet restore src/ScreenTimer.Server/ScreenTimer.Server.csproj

# Copy the rest of the sources and publish.
COPY src/ScreenTimer.Core/ src/ScreenTimer.Core/
COPY src/ScreenTimer.Contracts/ src/ScreenTimer.Contracts/
COPY src/ScreenTimer.Server/ src/ScreenTimer.Server/
RUN dotnet publish src/ScreenTimer.Server/ScreenTimer.Server.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "ScreenTimer.Server.dll"]
