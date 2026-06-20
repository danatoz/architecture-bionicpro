# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY bionicpro-auth.csproj .
RUN dotnet restore

COPY . .
RUN dotnet publish -c Release -o /app

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .

EXPOSE 5000
EXPOSE 5001

ENV ASPNETCORE_URLS=http://+:5000

ENTRYPOINT ["dotnet", "bionicpro-auth.dll"]
