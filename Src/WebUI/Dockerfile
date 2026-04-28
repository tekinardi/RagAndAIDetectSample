FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY WebUI/MyAiChatApp.WebUI.csproj WebUI/
RUN dotnet restore WebUI/MyAiChatApp.WebUI.csproj

COPY WebUI/ WebUI/

RUN dotnet publish WebUI/MyAiChatApp.WebUI.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 5250
ENV ASPNETCORE_URLS=http://+:5250
ENTRYPOINT ["dotnet", "MyAiChatApp.WebUI.dll"]
