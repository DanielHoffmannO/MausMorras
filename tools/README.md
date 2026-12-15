# tools

- `captura.sh URL saida.png [largura,altura] ["js a rodar antes da foto"]`: tira uma foto da página do jogo num Chrome de verdade (sem tela), esperando o jogo carregar. Exemplo: `tools/captura.sh http://192.168.0.122:7690/ /tmp/vila.png 1400,820`. O Chrome é um container descartável (`mm-chrome-captura-*`), removido ao terminar; não mexe no jogo.
- `captura.js`: o script que o `captura.sh` roda dentro de um container `node` para falar com o Chrome (não se usa sozinho).
