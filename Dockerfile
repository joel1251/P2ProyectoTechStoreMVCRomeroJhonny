# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build-env
WORKDIR /app

# Copy csproj and restore dependencies
COPY TechStoreMVC.csproj ./
RUN dotnet restore

# Copy the rest of the code and build
COPY . ./
RUN dotnet publish -c Release -o out

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build-env /app/out .

# Exposure port
EXPOSE 8080

# Install curl for healthcheck and create App_Data directory with correct permissions
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /app/App_Data && chown -R app:app /app/App_Data

# Run as non-root user
USER app

ENTRYPOINT ["dotnet", "TechStoreMVC.dll"]
