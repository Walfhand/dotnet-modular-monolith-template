#!/usr/bin/env bash
set -euo pipefail

docker buildx build --platform linux/amd64 --provenance=false --load \
  --file src/Api/Dockerfile \
  --label "org.opencontainers.image.source=$GITHUB_SERVER_URL/$GITHUB_REPOSITORY" \
  --label "org.opencontainers.image.revision=$GITHUB_SHA" \
  --tag "ghcr.io/${GITHUB_REPOSITORY,,}:sha-$GITHUB_SHA" .
