FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY BackTurnos.Api/BackTurnos.Api.csproj BackTurnos.Api/
COPY BackTurnos.Application/BackTurnos.Application.csproj BackTurnos.Application/
COPY BackTurnos.Infrastructure/BackTurnos.Infrastructure.csproj BackTurnos.Infrastructure/
RUN dotnet restore BackTurnos.Api/BackTurnos.Api.csproj
COPY BackTurnos.Api/ BackTurnos.Api/
COPY BackTurnos.Application/ BackTurnos.Application/
COPY BackTurnos.Infrastructure/ BackTurnos.Infrastructure/
RUN dotnet publish BackTurnos.Api/BackTurnos.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "BackTurnos.Api.dll"]
