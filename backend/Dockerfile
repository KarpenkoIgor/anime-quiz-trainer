FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY AnimeQuizTrainer.sln Directory.Build.props Directory.Packages.props ./
COPY src/AnimeQuizTrainer.Domain/AnimeQuizTrainer.Domain.csproj              src/AnimeQuizTrainer.Domain/
COPY src/AnimeQuizTrainer.Application/AnimeQuizTrainer.Application.csproj    src/AnimeQuizTrainer.Application/
COPY src/AnimeQuizTrainer.Infrastructure/AnimeQuizTrainer.Infrastructure.csproj src/AnimeQuizTrainer.Infrastructure/
COPY src/AnimeQuizTrainer.API/AnimeQuizTrainer.API.csproj                    src/AnimeQuizTrainer.API/
RUN dotnet restore src/AnimeQuizTrainer.API/AnimeQuizTrainer.API.csproj

COPY . .
RUN dotnet publish src/AnimeQuizTrainer.API/AnimeQuizTrainer.API.csproj \
    -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
# Npgsql 10 tries GSS encryption by default and logs an error because the image has no libgssapi.
# The database uses password authentication, so GSS is not needed.
ENV PGGSSENCMODE=disable
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "AnimeQuizTrainer.API.dll"]
