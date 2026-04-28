FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Domain/MyAiChatApp.Domain.csproj Domain/
COPY Application/MyAiChatApp.Application.csproj Application/
COPY Infrastructure/MyAiChatApp.Infrastructure.csproj Infrastructure/
COPY WebAPI/MyAiChatApp.WebAPI.csproj WebAPI/

RUN dotnet restore WebAPI/MyAiChatApp.WebAPI.csproj

COPY Domain/ Domain/
COPY Application/ Application/
COPY Infrastructure/ Infrastructure/
COPY WebAPI/ WebAPI/

RUN dotnet publish WebAPI/MyAiChatApp.WebAPI.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 5071
ENV ASPNETCORE_URLS=http://+:5071
ENTRYPOINT ["dotnet", "MyAiChatApp.WebAPI.dll"]
