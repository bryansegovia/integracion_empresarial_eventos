FROM node:24-alpine AS build
WORKDIR /ui
COPY package*.json ./
RUN npm ci
COPY src src
COPY tsconfig.json vite.config.ts index.html ./
RUN npm run build
FROM nginxinc/nginx-unprivileged:alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /ui/dist /usr/share/nginx/html
