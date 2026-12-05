# Build from the web folder: docker build web
FROM node:24-alpine AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund

COPY . .
# "demo" is the production build with the test users on the login screen. "production" never has them.
ARG CONFIGURATION=demo
RUN npx ng build --configuration "$CONFIGURATION"

FROM nginxinc/nginx-unprivileged:alpine
# The official image turns the template into the configuration when it starts, with API_URL from the environment.
COPY nginx.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /web/dist/stockflow-web/browser /usr/share/nginx/html
ENV API_URL=http://api:8080
EXPOSE 8080
