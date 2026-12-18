FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY . .
RUN for p in Api Worker OutboxPublisher Simulator; do dotnet publish src/NeivoFlow.$p -o /out/$p || exit 1; done
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER $APP_UID
ENTRYPOINT ["dotnet"]
