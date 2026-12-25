FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY LearnAble.BE.sln .
COPY src/LearnAble.API/LearnAble.API.csproj src/LearnAble.API/
COPY src/LearnAble.Services/LearnAble.Services.csproj src/LearnAble.Services/
COPY src/LearnAble.Repositories/LearnAble.Repositories.csproj src/LearnAble.Repositories/
COPY tests/LearnAble.Tests/LearnAble.Tests.csproj tests/LearnAble.Tests/

RUN dotnet restore src/LearnAble.API/LearnAble.API.csproj

COPY . .

RUN dotnet publish src/LearnAble.API/LearnAble.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
RUN apt-get update && apt-get install -y --no-install-recommends antiword ffmpeg poppler-utils tesseract-ocr tesseract-ocr-vie tesseract-ocr-eng libgtk-3-0 libgomp1 libatomic1 && rm -rf /var/lib/apt/lists/*
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "LearnAble.BE.API.dll"]
