FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Analytics.sln", "./"]

COPY ["Analytics/Analytics.csproj", "Analytics/"]
COPY ["Application/Application.csproj", "Application/"]
COPY ["Domain/Domain.csproj", "Domain/"]
COPY ["Infrastructure/Infrastructure.csproj", "Infrastructure/"]
COPY ["Contracts/Contracts.csproj", "Contracts/"]
COPY ["IntegrationTests/IntegrationTests.csproj", "IntegrationTests/"]
COPY ["UnitTests/UnitTests.csproj", "UnitTests/"]

COPY --from=shared [".", "/Shared/"]

RUN dotnet restore

COPY . .

WORKDIR "/src/Analytics"
RUN dotnet build -c Release -o /app/build

FROM build AS publish
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

ENTRYPOINT ["dotnet", "Analytics.dll"]