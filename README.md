# Mausmorras

Uma simulação de colônia em português: uma vila de fundadores que precisam sobreviver (caçar, plantar, construir, ter filhos, fugir do frio, enfrentar chefes nas masmorras) e que você guia com ordens, decisões e construções. **Um jogo só, dois clientes**: o navegador e o terminal mostram o MESMO mundo, com a mesma simulação.

Documentação em `docs/`: `ARQUITETURA.md` (como o código está organizado e as regras), `ESTRUTURA.md` (a árvore comentada), `ADICIONAR_UM_MODULO.md` (passo a passo para um assunto novo), `PLANO_MUNDO_GRANDE.md` e `IDEIAS.md`. Ferramentas em `tools/`.

## Como rodar

### No navegador (o jogo no ar)
Precisa do **SDK do .NET 10** (https://dotnet.microsoft.com/download/dotnet/10.0) ou de Docker.
```bash
dotnet run --project src/Mausmorras.Web                 # http://localhost:5000
# ou, com Docker:
docker build -f Dockerfile.web -t mausmorras-web . && docker run -p 7690:8080 -v mm-dados:/dados mausmorras-web
```
O servidor guarda o mundo em `MAUSMORRAS_DADOS` (um volume, no Docker) e só avança o tempo enquanto alguém está olhando.

### No terminal
```bash
dotnet run --project src/Mausmorras.Aplicativo
```
Pede um terminal de verdade, de preferência com 120x40 ou mais, com cores (`TERM=xterm-256color`). O mundo roda dentro do próprio programa e fica salvo em `~/.mausmorras` (ou em `MAUSMORRAS_DADOS`).

Para jogar no mundo do servidor web (o mesmo que o navegador está vendo), aponte para o WebSocket dele:
```bash
dotnet run --project src/Mausmorras.Aplicativo -- --servidor ws://HOST:7690/ws
# ou: MAUSMORRAS_SERVIDOR=ws://HOST:7690/ws
```
Com Docker, `docker build -t mausmorras-terminal . && docker run -p 7681:7681 -v mm-terminal:/dados mausmorras-terminal` serve o terminal no navegador em http://localhost:7681 (via ttyd).

### Teclas do terminal
O cursor (fundo amarelo) anda pelo mapa e a vista o acompanha. Não há mouse.

| Tecla | Ação |
|---|---|
| Setas (Shift: 8 casas), PgUp/PgDn | Mover o cursor |
| `Enter` ou `O` | Ordens e informações do ponto sob o cursor (o menu do botão direito do navegador): seguir, juntar ao grupo, mudar ofício, mandar para lá, guardar, posto, demolir, reforçar, abençoar, expedição, fúria, ficha... |
| `C` | Construir no cursor (menu numérico) |
| `P` | Pesquisas e festas |
| `D` | Decisão pendente (`1` aceita, `2` recusa) |
| `M` | Mini-mapa |
| `Espaço` | Pausa |
| `1` `2` `3` | Velocidade 1x, 3x, 10x |
| `Tab` | Trocar de andar (vila e cavernas) |
| `F` / `V` | Ir à pessoa selecionada / ao invasor |
| `X` | Soltar a seleção |
| `H` | Ajuda |
| `Esc` | Fecha o menu; depois solta a seleção; depois sai |

Dentro de um menu: o número ou a letra do item, ou setas e `Enter`; `Esc` volta.

Os dois Dockerfiles ficam na raiz: `Dockerfile.web` (o jogo no navegador, alvo `teste` incluso) e `Dockerfile` (o terminal via ttyd).

## Testes
```bash
docker build -f Dockerfile.web --target teste --build-arg CICLOS=300 .
```
Roda as provas e a simulação sem tela (`dotnet Mausmorras.Testes.dll N`, projeto `src/Mausmorras.Testes`) e as provas do cliente de terminal (`dotnet Mausmorras.Aplicativo.dll --teste`, que monta a tela em memória e confere o texto). Antes de um build pesado, confira `/proc/loadavg` e use `flock /tmp/mm-teste.lock`. As provas ficam fora da imagem final do jogo.

## Estrutura (resumo)
```
src/Mausmorras.Nucleo      o jogo (mapa, simulação, quadro e relógio), sem ASP.NET e sem terminal
src/Mausmorras.Web         cliente 1: host ASP.NET + wwwroot (navegador)
src/Mausmorras.Aplicativo  cliente 2: terminal
src/Mausmorras.Testes      provas e medições
docs/  tools/  Dockerfile.web  Dockerfile
```
