# ---- Build Stage ----
FROM mcr.microsoft.com/dotnet/sdk:10.0-preview AS build
WORKDIR /src

# Copy project file first for layer caching
COPY ModbusMasterGateway/ModbusMasterGateway.csproj ModbusMasterGateway/
RUN dotnet restore ModbusMasterGateway/ModbusMasterGateway.csproj

# Copy everything and publish
COPY ModbusMasterGateway/ ModbusMasterGateway/
RUN dotnet publish ModbusMasterGateway/ModbusMasterGateway.csproj \
    -c Release -o /app/publish

# ---- Runtime Stage ----
FROM mcr.microsoft.com/dotnet/runtime:10.0-preview AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Tell .NET to load appsettings.Docker.json automatically
ENV DOTNET_ENVIRONMENT=Docker

ENTRYPOINT ["dotnet", "ModbusMasterGateway.dll"]
