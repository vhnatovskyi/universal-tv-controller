FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/Directory.Build.props src/
COPY src/Shared/BraviaRemote.Shared.csproj src/Shared/
COPY src/Web/TvRemote.Web.csproj src/Web/
RUN dotnet restore src/Web/TvRemote.Web.csproj
COPY src/Shared/ src/Shared/
COPY src/Web/ src/Web/
RUN dotnet publish src/Web/TvRemote.Web.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM build AS tests
COPY tests/GoogleTvProtocol/ tests/GoogleTvProtocol/
COPY tests/WebServices/ tests/WebServices/
COPY tests/WebIntegration/ tests/WebIntegration/
RUN dotnet run --project tests/GoogleTvProtocol/GoogleTvProtocol.csproj -c Release
RUN dotnet run --project tests/WebServices/WebServices.csproj -c Release
RUN dotnet run --project tests/WebIntegration/WebIntegration.csproj -c Release

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# The named volume inherits ownership on first creation.
RUN mkdir /data && chown app:app /data && chmod 700 /data
USER app
ENV ASPNETCORE_URLS=http://0.0.0.0:8080 TVREMOTE_DATA=/data
EXPOSE 8080
ENTRYPOINT ["dotnet", "TvRemote.Web.dll"]
