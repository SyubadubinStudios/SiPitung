FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/SiPitung.Shared/ src/SiPitung.Shared/
COPY src/SiPitung.Engine/ src/SiPitung.Engine/
COPY src/SiPitung.Server/ src/SiPitung.Server/
RUN dotnet publish src/SiPitung.Server/SiPitung.Server.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5077
EXPOSE 5077
ENTRYPOINT ["dotnet", "SiPitung.Server.dll"]
