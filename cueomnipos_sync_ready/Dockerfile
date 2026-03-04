# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Copy solution and project files
COPY ["SnookerTableManagement.sln", "./"]
COPY ["SnookerTableManagement.Api/SnookerTableManagement.Api.csproj", "SnookerTableManagement.Api/"]
COPY ["SnookerTableManagement.Core/SnookerTableManagement.Core.csproj", "SnookerTableManagement.Core/"]
COPY ["SnookerTableManagement.Infrastructure/SnookerTableManagement.Infrastructure.csproj", "SnookerTableManagement.Infrastructure/"]

# Restore dependencies
RUN dotnet restore

# Copy all source code
COPY . .

# Build and publish
WORKDIR "/src/SnookerTableManagement.Api"
RUN dotnet build "SnookerTableManagement.Api.csproj" -c Release -o /app/build
RUN dotnet publish "SnookerTableManagement.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Expose port and start
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "SnookerTableManagement.Api.dll"]
