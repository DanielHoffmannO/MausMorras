# build -- o terminal é um cliente do MESMO jogo do navegador (src/Mausmorras.Nucleo); precisa também dos dados de símbolo/cor do wwwroot (embutidos)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src ./src
RUN dotnet publish src/Mausmorras.Aplicativo/Mausmorras.Aplicativo.csproj -c Release -o /app

# runtime -- expoe o jogo via navegador usando ttyd (serve um terminal real por websocket/xterm.js).
# DICA: por padrão o mundo roda dentro deste container (save em /dados, monte um volume).
# Para jogar no mundo do servidor web em vez disso, troque o ENTRYPOINT por: ... "dotnet", "Mausmorras.Aplicativo.dll", "--servidor", "ws://HOST:7690/ws"
# (ou defina MAUSMORRAS_SERVIDOR=ws://HOST:7690/ws).
FROM mcr.microsoft.com/dotnet/runtime:10.0
RUN apt-get update \
    && apt-get install -y --no-install-recommends ttyd \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENV TERM=xterm-256color MAUSMORRAS_DADOS=/dados
VOLUME /dados
EXPOSE 7681
ENTRYPOINT ["ttyd", "-p", "7681", "-W", "dotnet", "Mausmorras.Aplicativo.dll"]
