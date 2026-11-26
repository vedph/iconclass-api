# Iconclass API image.
# The Iconclass data files (a copy of https://github.com/iconclass/data)
# are expected in /data/iconclass (mount them as a volume): when the database
# is missing, the API seeds it from there on startup (see the container logs).

# Stage 1: base (uses target platform architecture for ASP.NET runtime)
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
EXPOSE 8080

# Stage 2: build/publish (SDK runs natively on host platform for speed)
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
ARG TARGETOS

WORKDIR /src

# Copy project files and source
COPY . .

# the local NuGet feed in nuget.config exists only on the dev machine:
# remove it from the container's copy (all packages come from nuget.org)
RUN dotnet nuget remove source local --configfile /src/nuget.config || true

# Use bash to map amd64 -> x64 and build for the target RID cleanly
RUN /bin/bash -c '\
    RID_ARCH="${TARGETARCH/amd64/x64}" && \
    dotnet publish "Iconclass.Api/Iconclass.Api.csproj" \
    -c Release \
    -r "${TARGETOS:-linux}-${RID_ARCH}" \
    --no-self-contained \
    -o /app/publish'

# Stage 3: final image
FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV Iconclass__DataDirectory=/data/iconclass
ENTRYPOINT ["dotnet", "Iconclass.Api.dll"]
