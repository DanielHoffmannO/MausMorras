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
| 1 | **Salão dos heróis**: títulos para quem matou dragão ou gigante, e os grandes mortos lembrados | Cria personagens para acompanhar entre as gerações | pequeno |
| 2 | **Obras caras** (biblioteca, estátua, farol) pagas com tesouro | O tesouro acumulado passa a ter destino e muda o mapa | médio |
| 3 | **Clima**: chuva, neve e tempestade com efeito na colheita e na visão | O mapa muda mesmo quando nada de grave acontece | médio |
| 4 | **Bichos de caça** na mata (cervo, javali) | Mais vida no mapa e outra fonte de comida | médio |
| 5 | **Minas nas serras** com um ofício de minerador | As serras deixam de ser só obstáculo | médio |
| 6 | **Masmorra nova** que se abre quando as três estão exploradas | Evita o fim de jogo parado | grande |
| 7 | **Barcos e píer** no rio e nos lagos | Dá função ao rio | médio |

## Feitas

- Mapa com rio, pontes, estradas, praias, flores, ruínas com tesouro, estações, luzes à noite e mini-mapa.
- Tela mais limpa: topo curto, legenda no `?`, painéis que abrem e fecham.
- O mundo fica parado quando nenhuma tela está aberta.
- Decisões para você: refugiados, mercador, festa e resgate aparecem na tela; sem resposta, vale a opção prudente.
- Clicar numa notícia da crônica leva a câmera até o lugar, com um quadro piscando.
