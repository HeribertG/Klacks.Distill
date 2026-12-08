# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Image of one Distill instance for a company server (docs/company-server.md): the API with the UI in wwwroot, the WhatsApp helper
# (built here with the toolchain pinned in Klacks.Distill.Helpers/go.mod) and the Signal helper (prebuilt by sm-build, passed in as
# the named build context "sm" and checked against deploy/distill-sm.pin). .NET is inside the image (owner decision 2026-12-07; MIT
# runtime from Microsoft's aspnet image). Runs as "app" (uid 1654); data in /var/lib/distill; no secret is part of the image (they come
# as files at run time, DISTILL_SECRETS_DIRECTORY). Build context: the repository root. The API embeds deploy/distill-sm.pin and
# deploy/distill-sm-signing.pub, so these two files are the only part of deploy/ in the build context.
#
# Build: docker buildx build -f company-server/docker/Dockerfile --build-context sm=<folder with distill-sm-linux-amd64 and
#        THIRD-PARTY-NOTICES.txt> --build-arg DISTILL_SM_SHA256=<pin> --build-arg DISTILL_COMMIT=<sha> --build-arg STT_VERSION=<pin> .

FROM node:24-bookworm-slim@sha256:f3690d9da7fcdea20facb2f14f08cbd0f6e442164d8b4bae44f11e850597b48f AS ui
WORKDIR /src
COPY Klacks.Distill.Ui/package.json Klacks.Distill.Ui/package-lock.json Klacks.Distill.Ui/
RUN cd Klacks.Distill.Ui && npm ci --ignore-scripts --no-audit --no-fund --loglevel=error
COPY Klacks.Distill.Ui/ Klacks.Distill.Ui/
RUN mkdir -p Klacks.Distill.Api/wwwroot && cd Klacks.Distill.Ui && NG_CLI_ANALYTICS=false npm run build --silent \
 && test -s /src/Klacks.Distill.Api/wwwroot/index.html

FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS api
WORKDIR /src
COPY Klacks.Distill.Api/ Klacks.Distill.Api/
COPY deploy/distill-sm.pin deploy/distill-sm-signing.pub deploy/
COPY --from=ui /src/Klacks.Distill.Api/wwwroot/ Klacks.Distill.Api/wwwroot/
RUN DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet publish Klacks.Distill.Api/Klacks.Distill.Api.csproj -c Release -r linux-x64 \
      --self-contained false -p:UseAppHost=false -o /out -v quiet -nologo \
 && rm -f /out/appsettings.Development.json

FROM golang:1.27.4-bookworm@sha256:ce59b41415e2524ae99926fe1f37ce48ba8c194dcbd2a56a65436cdcefa2bd34 AS wa
WORKDIR /src
COPY Klacks.Distill.Helpers/ Klacks.Distill.Helpers/
RUN cd Klacks.Distill.Helpers && GOTOOLCHAIN=local CGO_ENABLED=0 GOFLAGS= GOOS=linux GOARCH=amd64 GOAMD64=v1 \
      go build -trimpath -buildvcs=false -ldflags='-s -w -buildid=' -o /out/distill-wa ./cmd/distill-wa

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS final
ARG DISTILL_SM_SHA256
ARG DISTILL_COMMIT
ARG STT_VERSION
WORKDIR /app
COPY --from=api /out/ /app/
COPY --from=wa /out/distill-wa /app/helpers/distill-wa
COPY --from=sm distill-sm-linux-amd64 /app/helpers/distill-sm
COPY --from=sm THIRD-PARTY-NOTICES.txt /app/helpers/THIRD-PARTY-NOTICES-distill-sm.txt
COPY LICENSE /app/LICENSE
RUN echo "${DISTILL_SM_SHA256}  /app/helpers/distill-sm" | sha256sum --check --quiet - \
 && chmod 0755 /app/helpers/distill-wa /app/helpers/distill-sm \
 && wa="$(sha256sum /app/helpers/distill-wa | cut -d' ' -f1)" \
 && printf '{"Helpers":{"WhatsApp":{"Path":"/app/helpers/distill-wa","Sha256":"%s"},"Signal":{"Path":"/app/helpers/distill-sm","Sha256":"%s"}}}\n' \
      "$wa" "${DISTILL_SM_SHA256}" > /app/appsettings.Production.json \
 && mkdir -p /var/lib/distill && chown app:app /var/lib/distill && chmod 0700 /var/lib/distill
ENV ASPNETCORE_ENVIRONMENT=Production DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 HOME=/var/lib/distill
LABEL org.opencontainers.image.source="https://github.com/HeribertG/Klacks.Distill" \
      org.opencontainers.image.revision="${DISTILL_COMMIT}" \
      org.opencontainers.image.licenses="AGPL-3.0-only" \
      org.klacks.stt-version="${STT_VERSION}"
USER app
VOLUME /var/lib/distill
ENTRYPOINT ["dotnet", "/app/Klacks.Distill.Api.dll"]
