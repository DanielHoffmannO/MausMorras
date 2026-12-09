# Como o MausMorras está organizado

Três projetos em `src/`: `Mausmorras.Nucleo` (mapa e tipos de célula, usado pelos dois jogos), `Mausmorras.Aplicativo` (jogo do terminal, não mexer) e `Mausmorras.Web` (o jogo no navegador).

## Mausmorras.Web
- `Simulacao/Mundo.*.cs`: uma classe `Mundo` dividida por assunto. `Mundo.cs` tem o ciclo (`Avancar`); o resto é um assunto por arquivo.
  - mapa e bioma: `Geracao`, `Paisagem`, `Andar` (campos de distância das buscas)
  - gente: `Habitantes`, `Movimento`, `Oficios`, `Familia`, `Idade`, `Trabalho`
  - combate e chefes: `Combate`, `Chefes`, `Herois`, `Monstro.cs`
  - vila e cidades: `Sociedade`, `Obras`, `Cidades`, `Decisoes`, `Decretos`, `Comandos`
  - tempo e eventos: `Tempo`, `Clima`, `Desastres`, `Faxina`
  - `Cronica`, `Persistencia` (o save; campos novos entram como opcionais no fim do `Salvo`)
- Rede: `Program.cs` (WebSocket), `Relogio.cs` (dá corda no mundo e executa os comandos do jogador), `Visao.cs` (o que cada navegador vê), `Quadro.cs` (o que vai pela rede).
- Página: `wwwroot/index.html` (marcação), `estilo.css`, `js/*.js` (scripts clássicos carregados em ordem: dados, estado, rede, painel, mapa, controles, clima, principal).
- Testes: `dotnet Mausmorras.Web.dll --teste N` (via `docker build -f Dockerfile.web --target teste --build-arg CICLOS=N`).

## Onde as frentes se esbarram
`Quadro.cs` (todo dado novo para a tela), `Relogio.Executar` (todo comando novo), `Mundo.Persistencia.cs` (todo campo novo no save), `Mundo.Tempo.cs` / `Mundo.cs` (ganchos diários e do ciclo), `Teste.cs` e `wwwroot/js/painel.js`.
Regra: adicionar linhas no fim dessas listas e commitar pequeno, para os merges ficarem triviais.

## Ferramentas
`tools/captura.sh URL saida.png [largura,altura]` tira uma foto da página num Chrome real, com o jogo ao vivo.
