# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:9.0-alpine AS build
WORKDIR /src

COPY FashionShop.sln ./
COPY src/FashionShop.Domain/FashionShop.Domain.csproj src/FashionShop.Domain/
COPY src/FashionShop.Application/FashionShop.Application.csproj src/FashionShop.Application/
COPY src/FashionShop.Infrastructure/FashionShop.Infrastructure.csproj src/FashionShop.Infrastructure/
COPY src/FashionShop.Api/FashionShop.Api.csproj src/FashionShop.Api/

RUN dotnet restore src/FashionShop.Api/FashionShop.Api.csproj

COPY src/ src/
RUN dotnet publish src/FashionShop.Api/FashionShop.Api.csproj -c Release -o /app/publish --no-restore

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime
WORKDIR /app

RUN apk add --no-cache icu-libs curl
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    ASPNETCORE_URLS=http://+:5000

COPY --from=build /app/publish .
RUN mkdir -p /app/uploads

EXPOSE 5000
HEALTHCHECK --interval=15s --timeout=5s --retries=3 CMD curl -f http://localhost:5000/health || exit 1

ENTRYPOINT ["dotnet", "FashionShop.Api.dll"]
