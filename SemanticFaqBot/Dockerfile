# ── Build stage ───────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source

COPY SemanticFaqBot.sln .
COPY src/FaqBot.Api/FaqBot.Api.csproj          src/FaqBot.Api/
COPY src/FaqBot.VbNet/FaqBot.VbNet.vbproj      src/FaqBot.VbNet/
COPY tests/FaqBot.Tests/FaqBot.Tests.csproj    tests/FaqBot.Tests/
RUN dotnet restore

COPY . .
RUN dotnet publish src/FaqBot.Api/FaqBot.Api.csproj \
    -c Release -o /app/publish --no-restore

# ── Runtime stage ─────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN adduser --disabled-password --gecos "" appuser
USER appuser

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "FaqBot.Api.dll"]
