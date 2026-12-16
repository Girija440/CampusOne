
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["CampusOne.csproj", "./"]
RUN dotnet restore "CampusOne.csproj"

COPY . .
RUN dotnet publish "CampusOne.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p /app/App_Data/AdmissionDocuments /app/App_Data/AssignmentResources /app/App_Data/AssignmentSubmissions /app/App_Data/DataProtection-Keys && \
    chown -R $APP_UID:$APP_UID /app/App_Data
USER $APP_UID
ENTRYPOINT ["dotnet", "CampusOne.dll"]
