# syntax=docker/dockerfile:1.7

# -------- Stage 1: build the Vue app --------
FROM node:20-alpine AS build

WORKDIR /app

# Restore first for layer cache reuse.
COPY package.json package-lock.json ./

# openapi-typescript peers typescript@^5; the repo uses TS 6 — align locally via
# legacy-peer-deps until the dependency graph is unified (Docker must match CI).
RUN npm ci --legacy-peer-deps

# Copy the rest of the source and produce dist/.
COPY . .

RUN npm run build

# -------- Stage 2: nginx runtime serving the SPA --------
FROM nginx:1.31-alpine AS runtime

# Minimal config with SPA history-fallback.
COPY nginx.conf /etc/nginx/conf.d/default.conf

COPY --from=build /app/dist /usr/share/nginx/html

EXPOSE 80

# Inherit the default nginx CMD ["nginx", "-g", "daemon off;"] from the base image.
