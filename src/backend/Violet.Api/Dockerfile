# syntax=docker/dockerfile:1.7

# Build context is src/backend/ (the whole solution); the Api project
# references sibling projects (Domain, Application, Infrastructure).

# -------- Stage 1: restore + publish --------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

WORKDIR /src

# Copy solution + central package props first so restore layers cache.
COPY Violet.sln Directory.Packages.props ./

# Copy every project file (just the csprojs) to maximise restore cache reuse.
COPY Violet.Domain/Violet.Domain.csproj Violet.Domain/
COPY Violet.Application/Violet.Application.csproj Violet.Application/
COPY Violet.Infrastructure/Violet.Infrastructure.csproj Violet.Infrastructure/
COPY Violet.Api/Violet.Api.csproj Violet.Api/
COPY Violet.Api.Tests/Violet.Api.Tests.csproj Violet.Api.Tests/

RUN dotnet restore Violet.Api/Violet.Api.csproj

# Now copy the full source and publish just the Api project. The publish
# re-runs restore implicitly so transitive ProjectReference graphs are
# definitely populated (avoids CS0234 from stale-graph edge cases).
COPY Violet.Domain/ Violet.Domain/
COPY Violet.Application/ Violet.Application/
COPY Violet.Infrastructure/ Violet.Infrastructure/
COPY Violet.Api/ Violet.Api/

RUN dotnet publish Violet.Api/Violet.Api.csproj \
    -c Release \
    -o /out \
    /p:UseAppHost=false

# -------- Stage 2: aspnet runtime --------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime

ENV DOTNET_RUNNING_IN_CONTAINER=true \
    ASPNETCORE_URLS=http://+:8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1

WORKDIR /app

COPY --from=build /out ./

# The aspnet base image ships a non-root `app` user (uid/gid 1654).
USER app

EXPOSE 8080

ENTRYPOINT ["dotnet", "Violet.Api.dll"]
