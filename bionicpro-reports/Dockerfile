FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 80
ENV ASPNETCORE_URLS=http://+:80

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["BionicProReports/BionicProReports.csproj", "BionicProReports/"]
RUN dotnet restore "BionicProReports/BionicProReports.csproj"
COPY . .
WORKDIR "/src/BionicProReports"
RUN dotnet build "BionicProReports.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "BionicProReports.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "BionicProReports.dll"]
