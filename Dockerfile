FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["ControlVacaciones.web/ControlVacaciones.web.csproj", "ControlVacaciones.web/"]
COPY ["ControlVacaciones.web.Client/ControlVacaciones.web.Client.csproj", "ControlVacaciones.web.Client/"]
RUN dotnet restore "ControlVacaciones.web/ControlVacaciones.web.csproj"
COPY . .
WORKDIR "/src/ControlVacaciones.web"
RUN dotnet build -c Release -o /app/build

FROM build AS publish
RUN dotnet publish -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "ControlVacaciones.web.dll"]