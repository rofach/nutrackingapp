FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY NutritionTrackingApp.sln ./
COPY src/NutritionTrackingApp.Domain/NutritionTrackingApp.Domain.csproj src/NutritionTrackingApp.Domain/
COPY src/NutritionTrackingApp.Application/NutritionTrackingApp.Application.csproj src/NutritionTrackingApp.Application/
COPY src/NutritionTrackingApp.Infrastructure/NutritionTrackingApp.Infrastructure.csproj src/NutritionTrackingApp.Infrastructure/
COPY src/NutritionTrackingApp.Api/NutritionTrackingApp.Api.csproj src/NutritionTrackingApp.Api/

RUN dotnet restore src/NutritionTrackingApp.Api/NutritionTrackingApp.Api.csproj

COPY src/ src/
RUN dotnet publish src/NutritionTrackingApp.Api/NutritionTrackingApp.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV HttpsRedirection__Enabled=false

EXPOSE 8080

COPY --from=build /app/publish ./

ENTRYPOINT ["dotnet", "NutritionTrackingApp.Api.dll"]
