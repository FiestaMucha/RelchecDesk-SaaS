ARG REG=mcr
ARG DOM=microsoft.com
FROM ${REG}.${DOM}/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

FROM ${REG}.${DOM}/dotnet/sdk:8.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["RelchecDesk-SaaS/RelchecDesk-SaaS.csproj", "RelchecDesk-SaaS/"]
COPY ["RelchecDesk-SaaS.Client/RelchecDesk-SaaS.Client.csproj", "RelchecDesk-SaaS.Client/"]
RUN dotnet restore "./RelchecDesk-SaaS/RelchecDesk-SaaS.csproj"
COPY . .
WORKDIR "/src/RelchecDesk-SaaS"
RUN dotnet build "./RelchecDesk-SaaS.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./RelchecDesk-SaaS.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "RelchecDesk-SaaS.dll"]
