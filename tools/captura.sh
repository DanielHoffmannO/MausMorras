#!/usr/bin/env bash
# Tira uma foto da página do jogo num Chrome de verdade (sem tela), com os dados ao vivo.
# uso: tools/captura.sh [url] [saida.png] [largura,altura]
# Exemplos: tools/captura.sh http://192.168.0.122:7690/ /tmp/vila.png 1400,820
#           tools/captura.sh http://192.168.0.122:7690/ /tmp/celular.png 390,780
set -euo pipefail
URL=${1:-http://localhost:7690/}; SAIDA=${2:-captura.png}; TAMANHO=${3:-1400,820}
PASTA=$(mktemp -d); trap 'rm -rf "$PASTA"' EXIT; chmod 777 "$PASTA"
docker run --rm --network host -e HOME=/tmp -v "$PASTA:/d" zenika/alpine-chrome:latest \
  --no-sandbox --headless --disable-gpu --hide-scrollbars --window-size="$TAMANHO" \
  --timeout=10000 --run-all-compositor-stages-before-draw --screenshot=/d/foto.png "$URL" >/dev/null 2>&1
cp "$PASTA/foto.png" "$SAIDA" && echo "$SAIDA"
