FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Platform/Services/Catalog/Catlog.API/Catalog.API.csproj", "Platform/Services/Catalog/Catlog.API/"]
COPY ["Platform/Services/Catalog/Catlog.BLL/Catalog.BLL.csproj", "Platform/Services/Catalog/Catlog.BLL/"]
COPY ["Platform/Services/Catalog/Catlog.DAL/Catalog.DAL.csproj", "Platform/Services/Catalog/Catlog.DAL/"]
COPY ["Platform/Services/Catalog/Catalog.Domain/Catalog.Domain.csproj", "Platform/Services/Catalog/Catalog.Domain/"]
COPY ["Platform/Platform.ServiceDefaults/Platform.ServiceDefaults.csproj", "Platform/Platform.ServiceDefaults/"]

RUN dotnet restore "Platform/Services/Catalog/Catlog.API/Catalog.API.csproj"

COPY . .
WORKDIR "/src/Platform/Services/Catalog/Catlog.API"
RUN dotnet build "Catalog.API.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Catalog.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Catalog.API.dll"]