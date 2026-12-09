# Ideias para o jogo web

Fila de novidades, da que mais acrescenta para a que menos acrescenta.

## Como funciona uma rodada

1. Pegar a primeira ideia da fila.
2. Implementar, testar (`docker build -f Dockerfile.web --target teste .`) e fazer um commit local.
3. Mover para "Feitas" com uma linha dizendo o que muda para quem joga.
4. Se a fila ficar com menos de 5, propor ideias novas.

Publicar (recriar o `mausmorras-web`) é um passo à parte e precisa de OK. Nada de push.
O jogo de terminal continua como está.

## Fila

| # | Ideia | Por que acrescenta | Tamanho |
|---|-------|--------------------|---------|
| 1 | **Decisões para você**: refugiados no portão, mercador suspeito, pedido de socorro numa caverna | Hoje quem assiste quase não precisa fazer nada; escolher muda o rumo da vila | médio |
| 2 | **Clicar na crônica leva ao lugar** do acontecimento | Dá para ver a invasão, o desabamento ou a morte, não só ler | pequeno |
| 3 | **Salão dos heróis**: títulos para quem matou dragão ou gigante, e os grandes mortos lembrados | Cria personagens para acompanhar entre as gerações | pequeno |
| 4 | **Obras caras** (biblioteca, estátua, farol) pagas com tesouro | O tesouro acumulado passa a ter destino e muda o mapa | médio |
| 5 | **Clima**: chuva, neve e tempestade com efeito na colheita e na visão | O mapa muda mesmo quando nada de grave acontece | médio |
| 6 | **Bichos de caça** na mata (cervo, javali) | Mais vida no mapa e outra fonte de comida | médio |
| 7 | **Minas nas serras** com um ofício de minerador | As serras deixam de ser só obstáculo | médio |
| 8 | **Masmorra nova** que se abre quando as três estão exploradas | Evita o fim de jogo parado | grande |
| 9 | **Barcos e píer** no rio e nos lagos | Dá função ao rio | médio |

## Feitas

- Mapa com rio, pontes, estradas, praias, flores, ruínas com tesouro, estações, luzes à noite e mini-mapa.
- Tela mais limpa: topo curto, legenda no `?`, painéis que abrem e fecham.
- O mundo fica parado quando nenhuma tela está aberta.
