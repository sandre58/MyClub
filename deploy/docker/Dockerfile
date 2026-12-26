# Production image of Play'Up: the Host, the web client and the migration bundles.
# Build from the repository root: docker build -f deploy/docker/Dockerfile .

FROM node:22 AS web-build
WORKDIR /src
COPY package.json package-lock.json ./
COPY src/DesignSystem/web/package.json src/DesignSystem/web/
COPY src/PlayUp/web/package.json src/PlayUp/web/
RUN npm ci
COPY src/DesignSystem/web src/DesignSystem/web
COPY src/PlayUp/web src/PlayUp/web
RUN npm run web -- build:delivery

# The web client alone. An existing delivery build replaces this stage: --build-context web=<dist folder>
FROM scratch AS web
COPY --from=web-build /src/src/PlayUp/web/dist/ /

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
# The architecture of the image: the bundles must match its runtime.
ARG TARGETARCH
ARG VERSION=0.0.0
WORKDIR /src
COPY . .
COPY --from=web / /web-dist/
RUN dotnet publish src/PlayUp/MyClub.PlayUp.Host --configuration Release --output /out -p:PlayUpWebDist=/web-dist -p:Version="$VERSION" \
    && dotnet tool restore \
    && BUNDLE_SELF_CONTAINED=false bash build/build-migration-bundles.sh "linux-$([ "$TARGETARCH" = arm64 ] && echo arm64 || echo x64)" /out/bundles \
    && bash build/write-release-manifest.sh /out/release.json "$VERSION"

FROM mcr.microsoft.com/dotnet/aspnet:11.0
ARG VERSION=0.0.0
LABEL org.opencontainers.image.title="Play'Up" \
      org.opencontainers.image.source="https://github.com/sandre58/MyClub" \
      org.opencontainers.image.version="$VERSION"
WORKDIR /app
COPY --from=build /out ./
# A new named volume takes the owner of the folder it is mounted on.
RUN mkdir -p /data/media && chown "$APP_UID" /data/media
USER $APP_UID
ENV ASPNETCORE_ENVIRONMENT=Production \
    Media__StorageRoot=/data/media
ENTRYPOINT ["dotnet", "MyClub.PlayUp.Host.dll"]
