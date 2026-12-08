FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Finance.Api/Finance.Api.csproj Finance.Api/
COPY Finance.Application/Finance.Application.csproj Finance.Application/
COPY Finance.Domain/Finance.Domain.csproj Finance.Domain/
COPY Finance.Infrastructure/Finance.Infrastructure.csproj Finance.Infrastructure/
RUN dotnet restore Finance.Api/Finance.Api.csproj
COPY . .
RUN dotnet publish Finance.Api/Finance.Api.csproj --no-restore -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 ConnectionStrings__FinanceDb="Data Source=/app/data/finance.db"
COPY --from=build /out ./
RUN mkdir -p /app/data && chown app:app /app/data
USER $APP_UID
ENV HOME=/app/data
EXPOSE 8080
ENTRYPOINT ["dotnet", "Finance.Api.dll"]
