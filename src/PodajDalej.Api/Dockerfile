FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props global.json ./
COPY src/PodajDalej.Domain/PodajDalej.Domain.csproj src/PodajDalej.Domain/
COPY src/PodajDalej.Application/PodajDalej.Application.csproj src/PodajDalej.Application/
COPY src/PodajDalej.Infrastructure/PodajDalej.Infrastructure.csproj src/PodajDalej.Infrastructure/
COPY src/PodajDalej.Api/PodajDalej.Api.csproj src/PodajDalej.Api/
RUN dotnet restore src/PodajDalej.Api/PodajDalej.Api.csproj

COPY src/ src/
RUN dotnet publish src/PodajDalej.Api/PodajDalej.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PodajDalej.Api.dll"]
