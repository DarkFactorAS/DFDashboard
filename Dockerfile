# Build context: the DFDashboard folder (docker build -t dfdashboard .)
FROM node:22-alpine AS client
WORKDIR /client
COPY package.json package-lock.json* vite.config.js index.html ./
COPY js/ ./js/
COPY css/ ./css/
RUN if [ -f package-lock.json ]; then npm ci; else npm install; fi
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY dfdashboard.csproj ./
RUN dotnet restore dfdashboard.csproj
COPY . ./
RUN dotnet publish dfdashboard.csproj --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app/publish/ .
COPY --from=client /client/dist/ ./wwwroot/
EXPOSE 8080
# Pass the token at run time: docker run -e GITHUB_TOKEN=... -p 8080:8080 dfdashboard
USER app
ENTRYPOINT ["dotnet", "/app/dfdashboard.dll"]
