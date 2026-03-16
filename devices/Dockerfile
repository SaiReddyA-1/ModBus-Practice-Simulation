# ---- Build Stage ----
FROM mcr.microsoft.com/dotnet/sdk:10.0-preview AS build
WORKDIR /src

# Copy project file first for layer caching
COPY ModbusDeviceSimulator/ModbusDeviceSimulator.csproj ModbusDeviceSimulator/
RUN dotnet restore ModbusDeviceSimulator/ModbusDeviceSimulator.csproj

# Copy everything and publish
COPY ModbusDeviceSimulator/ ModbusDeviceSimulator/
RUN dotnet publish ModbusDeviceSimulator/ModbusDeviceSimulator.csproj \
    -c Release -o /app/publish

# ---- Runtime Stage ----
FROM mcr.microsoft.com/dotnet/runtime:10.0-preview AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "ModbusDeviceSimulator.dll"]
