FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY GuessTheCharacter.sln ./
COPY src/GuessTheCharacter.Domain/GuessTheCharacter.Domain.csproj src/GuessTheCharacter.Domain/
COPY src/GuessTheCharacter.Application/GuessTheCharacter.Application.csproj src/GuessTheCharacter.Application/
COPY src/GuessTheCharacter.Infrastructure/GuessTheCharacter.Infrastructure.csproj src/GuessTheCharacter.Infrastructure/
COPY src/GuessTheCharacter.Api/GuessTheCharacter.Api.csproj src/GuessTheCharacter.Api/
RUN dotnet restore src/GuessTheCharacter.Api/GuessTheCharacter.Api.csproj

COPY src/ src/
COPY data/ data/
RUN dotnet publish src/GuessTheCharacter.Api/GuessTheCharacter.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

USER $APP_UID
COPY --from=build /app/publish ./
ENTRYPOINT ["dotnet", "GuessTheCharacter.Api.dll"]
