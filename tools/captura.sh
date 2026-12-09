#!/usr/bin/env bash
# Tira uma foto da página do jogo num Chrome de verdade (sem tela), esperando o jogo carregar.
# uso: tools/captura.sh [url] [saida.png] [largura,altura] ["js a rodar antes da foto"]
# exemplos:
#   tools/captura.sh http://192.168.0.122:7690/ /tmp/vila.png 1400,820
#   tools/captura.sh http://192.168.0.122:7690/ /tmp/celular.png 390,780 "document.getElementById('b-painel').onpointerdown?.(); document.getElementById('b-painel').click()"
# O Chrome é um container descartável (mm-chrome-captura), removido ao terminar; não mexe no jogo.
set -euo pipefail
URL=${1:-http://localhost:7690/}; SAIDA=${2:-captura.png}; TAMANHO=${3:-1400,820}; ANTES=${4:-}
L=${TAMANHO%,*}; A=${TAMANHO#*,}
AQUI=$(cd "$(dirname "$0")" && pwd); PASTA=$(mktemp -d); chmod 777 "$PASTA"
NOME=mm-chrome-captura-$$; PORTA=$((9300 + RANDOM % 500))
trap 'docker rm -f "$NOME" >/dev/null 2>&1 || true; rm -rf "$PASTA"' EXIT
docker run -d --rm --name "$NOME" --network host zenika/alpine-chrome:latest --no-sandbox --headless --disable-gpu \
  --remote-debugging-port=$PORTA --remote-debugging-address=127.0.0.1 about:blank >/dev/null
docker run --rm --network host -e PORTA_CHROME=$PORTA -v "$AQUI/captura.js:/captura.js:ro" -v "$PASTA:/saida" node:22-alpine \
  node /captura.js "$URL" /saida/foto.png "$L" "$A" "$ANTES"
cp "$PASTA/foto.png" "$SAIDA"; echo "$SAIDA"
