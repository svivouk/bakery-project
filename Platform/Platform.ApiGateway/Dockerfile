FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Platform/Platform.ApiGateway/Platform.ApiGateway.csproj", "Platform/Platform.ApiGateway/"]
COPY ["Platform/Platform.ServiceDefaults/Platform.ServiceDefaults.csproj", "Platform/Platform.ServiceDefaults/"]

RUN dotnet restore "Platform/Platform.ApiGateway/Platform.ApiGateway.csproj"

COPY . .
WORKDIR "/src/Platform/Platform.ApiGateway"
RUN dotnet build "Platform.ApiGateway.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Platform.ApiGateway.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Platform.ApiGateway.dll"]