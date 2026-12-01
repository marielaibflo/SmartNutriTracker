# Imagen para publicar SmartNutriTracker (Render u otro hosting con Docker).
# Compila solo el proyecto web; las pruebas se ejecutan en GitHub Actions.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY SmartNutriTracker.Web/SmartNutriTracker.Web.csproj SmartNutriTracker.Web/
RUN dotnet restore SmartNutriTracker.Web/SmartNutriTracker.Web.csproj
COPY SmartNutriTracker.Web/ SmartNutriTracker.Web/
RUN dotnet publish SmartNutriTracker.Web/SmartNutriTracker.Web.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
# La app guarda aquí su copia local de la base (SmartNutriTracker.db): la carpeta debe ser escribible.
RUN chown -R $APP_UID /app
USER $APP_UID
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:10000
EXPOSE 10000
ENTRYPOINT ["dotnet", "SmartNutriTracker.Web.dll"]
