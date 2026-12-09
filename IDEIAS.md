# Ideias para o jogo web

Fila de novidades, da que mais acrescenta para a que menos acrescenta.

## Como funciona uma rodada

1. Pegar a primeira ideia da fila.
2. Implementar, testar (`docker build -f Dockerfile.web --target teste .`) e fazer um commit local.
3. Mover para "Feitas" com uma linha dizendo o que muda para quem joga.
4. Se a fila ficar com menos de 5, propor ideias novas.

Depois de testada, a novidade pode ser publicada (recriar o `mausmorras-web`), guardando antes a imagem e o save anteriores. Nada de push.
O jogo de terminal continua como está.

## Fila

| # | Ideia | Por que acrescenta | Tamanho |
|---|-------|--------------------|---------|
| 1 | **Mais interações** com pessoas, cidades e lugares (pedido) | Quem joga age, não só assiste | médio |
| 2 | **Mapas novos**: outros tipos de masmorra e de região (pedido) | Lugares diferentes para descobrir | grande |
| 3 | **Bichos de caça** na mata (cervo, javali) | Mais vida no mapa e outra fonte de comida | médio |
| 4 | **Barcos e píer** no rio e nos lagos | Dá função ao rio | médio |
| 5 | **Estações com festas e feiras**: festival da colheita, feira do inverno, com efeito e decisão | O ano ganha ritmo e datas para esperar | médio |
| 6 | **Guerras entre cidades vizinhas** que o jogador pode apaziguar ou aproveitar | As cidades deixam de ser só números | grande |
| 7 | **Pesquisa e oficinas** (arco, aço, medicina) com custo e prazo | Dá um rumo de longo prazo à vila | médio |
| 8 | **Missões do mapa**: ruínas com enigmas, covis de bandidos, caravanas a escoltar | Motivo para explorar além do dragão | médio |
| 9 | **Casamentos, rivalidades e linhagens** que aparecem na crônica | Pessoas com história própria | médio |
| 10 | **Modo foto/replay**: guardar o resumo de cada dia e mostrar um gráfico da vila | Ver a história do mundo | pequeno |

## Feitas

- Mapa com rio, pontes, estradas, praias, flores, ruínas com tesouro, estações, luzes à noite e mini-mapa.
- Tela mais limpa: topo curto, legenda no `?`, painéis que abrem e fecham.
- O mundo fica parado quando nenhuma tela está aberta.
- Decisões para você: refugiados, mercador, festa e resgate aparecem na tela; sem resposta, vale a opção prudente.
- Clicar numa notícia da crônica leva a câmera até o lugar, com um quadro piscando.
- Salão dos heróis: quem derruba um chefe ganha título, e os grandes mortos ficam lembrados.
- Mapa quase três vezes maior (600×400) com quatro cidades vizinhas que crescem, estradas, caravanas que trazem comida e tesouro, presente e pedido de ajuda. O mundo foi zerado por causa do tamanho novo.
- Progressão da cidade: biblioteca (aprendem mais depressa), estátua dos heróis (caravanas mais cheias), castelo (reino, com quatro torres), casas de pedra que aumentam a população, e a vila guarda tesouro para a próxima obra grande.
- Tela e controles: no celular o painel vira uma gaveta e os botões ficam maiores, construir no toque pede um segundo toque para confirmar, e no teclado há atalhos (espaço, 1 2 3, setas, C, M, P).
- Chefes: painel com a vida de cada um e onde está; você escolhe quem enfrentar, paga a fúria de batalha (300 de tesouro) ou chama a expedição de volta; ao matar o dragão você decide dividir ou guardar o tesouro.
- Seleção em grupo: modo Grupo (tecla G) arrasta uma caixa no mapa, Shift+clique soma gente; o grupo todo recebe ordem ou ofício de uma vez.
- Decretos: racionamento (come menos, luta pior) e jornada dupla (traz mais, passa mais fome), um por vez.
- Clima: chuva (colheita melhor), neve e tempestade (mais fome), com chuva, neve e raios desenhados por cima do mapa.
- Capitã da guarda e conversa com a gente da vila (frente combate).
- Gruta Gelada (masmorra D, três andares de gelo, neve e geleiras; morcegos, lobos gelados, yetis e o Colosso de Gelo no fundo). Save antigo ganha a gruta ao carregar.
- Minas nas serras e o ofício de minerador (frente mapas).
- HUD: avisos no mapa, ficha com barras, gaveta do painel no celular, noite mais legível (frente telas).

## Notas para o Daniel

- Depois do castelo a progressão acaba (por volta do dia 20 de um mundo novo). Falta decidir o que vem depois do reino: nova era, vassalagem das cidades vizinhas ou outra coisa.
  Propostas para escolher (nenhuma foi implementada):
  1. **Era do Império**: o reino pode conquistar ou fazer vassalas as cidades vizinhas (tributo em caravanas, exércitos, rebeliões). A vitória é dominar todas.
  2. **Grandes obras e legado**: obras como catedral, observatório e porto, cada uma com um benefício permanente; ao completar a última a vila vira uma "maravilha" e o mundo pode recomeçar com um herói herdado.
  3. **Crise crescente**: depois do reino, ondas de invasão e um segundo dragão ficam mais fortes a cada ano; o jogo vira sobreviver o máximo de anos e bater o recorde do mundo anterior.
