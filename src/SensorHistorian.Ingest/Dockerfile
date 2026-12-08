FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src/
COPY SensorHistorian.Ingest.csproj /src/
RUN dotnet restore
COPY . /src/
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:10.0
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app/
COPY --from=build /app/publish /app/
CMD ["dotnet", "SensorHistorian.Ingest.dll"]
