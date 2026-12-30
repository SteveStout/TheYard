# The rendering service's image (ADR: A rendering service beside the API).
#
# Two stages. The first builds the service from the site's own sources with the
# site's own config (render/vite.config.ts), so every class name it writes is the
# class name the browser's bundle uses; the build carries React and everything
# else inside it. The second is Node and that build, with no node_modules, no
# sources and no package manager: what runs is one folder of JavaScript and the
# door, render/server.mjs.
#
# It is built from the repository's root, the same context as the API's image:
#   docker build -f render/Dockerfile -t theyard-render .

# #region build
FROM mirror.gcr.io/library/node:24-alpine AS build
WORKDIR /src
COPY package*.json ./
RUN npm ci
COPY vite.config.ts tsconfig.json tsconfig.app.json tsconfig.node.json ./
COPY src ./src
# The recommendations file too: the page draws one blank place per entry in it, read at build time.
COPY data/recommendations.json ./data/recommendations.json
# The hook on each page and the quality history its landing chart is drawn from, both read at build time, so the
# first screen draws with no read (ADR-132).
COPY data/hooks.json ./data/hooks.json
COPY data/quality-history.json ./data/quality-history.json
# The Verified section's two switches, read at build time (src/lib/verified.ts).
COPY data/verified.json ./data/verified.json
# The changelog's dated lines and CodeRabbit's newest row, which the build reads for the landing's releases of the
# week and the header's gate badge (vite.config.ts, release-facts; ADR-132).
COPY docs/CHANGELOG.md ./docs/CHANGELOG.md
COPY data/coderabbit-findings.json ./data/coderabbit-findings.json
# The gate run that shipped this version and the newest version the gate stopped, for the badge's link and the
# landing's line (release-facts, G5's data).
COPY data/test-results.json ./data/test-results.json
COPY data/gate-reds.json ./data/gate-reds.json
# The gates the factory page's station line draws its names from, read at build time (src/lib/gates.ts).
COPY data/gates.json ./data/gates.json
COPY render ./render
RUN npx vite build --config render/vite.config.ts
# #endregion build

# #region run
FROM mirror.gcr.io/library/node:24-alpine AS run
WORKDIR /app
# React reads this when it loads: production is its faster renderer, without the development checks.
ENV NODE_ENV=production
COPY --from=build --chown=node:node /src/dist-render ./dist-render
COPY --chown=node:node render/server.mjs ./render/server.mjs
# The build it was made from, which it must match before it draws for an API (render/render.ts).
ARG APP_VERSION=dev
ARG APP_COMMIT=local
ENV APP_VERSION=${APP_VERSION}
ENV APP_COMMIT=${APP_COMMIT}
ENV PORT=8080
EXPOSE 8080
USER node
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 CMD wget -qO- http://localhost:8080/healthz || exit 1
CMD ["node", "render/server.mjs"]
# #endregion run
