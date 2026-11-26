FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Primero solo los archivos de proyecto: la capa de restore se cachea mientras no cambien dependencias.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/MesaAyuda.Dominio/MesaAyuda.Dominio.csproj src/MesaAyuda.Dominio/
COPY src/MesaAyuda.Aplicacion/MesaAyuda.Aplicacion.csproj src/MesaAyuda.Aplicacion/
COPY src/MesaAyuda.Infraestructura/MesaAyuda.Infraestructura.csproj src/MesaAyuda.Infraestructura/
COPY src/MesaAyuda.Api/MesaAyuda.Api.csproj src/MesaAyuda.Api/
RUN dotnet restore src/MesaAyuda.Api/MesaAyuda.Api.csproj
COPY src ./src
RUN dotnet publish src/MesaAyuda.Api/MesaAyuda.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /data && chown -R $APP_UID /data
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MesaAyuda.Api.dll"]
