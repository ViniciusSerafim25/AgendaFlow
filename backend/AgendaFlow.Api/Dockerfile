# Imagem da API. Contexto: a raiz do repositório (usa os Directory.*.props de lá).
#   docker build -f backend/AgendaFlow.Api/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Só os .csproj primeiro: o restore fica em cache enquanto as dependências não mudam.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY backend/AgendaFlow.Domain/AgendaFlow.Domain.csproj backend/AgendaFlow.Domain/
COPY backend/AgendaFlow.Application/AgendaFlow.Application.csproj backend/AgendaFlow.Application/
COPY backend/AgendaFlow.Infrastructure/AgendaFlow.Infrastructure.csproj backend/AgendaFlow.Infrastructure/
COPY backend/AgendaFlow.Api/AgendaFlow.Api.csproj backend/AgendaFlow.Api/
RUN dotnet restore backend/AgendaFlow.Api/AgendaFlow.Api.csproj

COPY backend/AgendaFlow.Domain/ backend/AgendaFlow.Domain/
COPY backend/AgendaFlow.Application/ backend/AgendaFlow.Application/
COPY backend/AgendaFlow.Infrastructure/ backend/AgendaFlow.Infrastructure/
COPY backend/AgendaFlow.Api/ backend/AgendaFlow.Api/
RUN dotnet publish backend/AgendaFlow.Api/AgendaFlow.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Usuário sem privilégios que já vem na imagem; a API escuta na 8080.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "AgendaFlow.Api.dll"]
