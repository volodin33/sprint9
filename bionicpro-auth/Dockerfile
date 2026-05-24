FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY BionicProAuth/BionicProAuth.csproj BionicProAuth/
RUN dotnet restore BionicProAuth/BionicProAuth.csproj

COPY BionicProAuth/ BionicProAuth/
RUN dotnet publish BionicProAuth/BionicProAuth.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:80
EXPOSE 80

ENTRYPOINT ["dotnet", "BionicProAuth.dll"]
