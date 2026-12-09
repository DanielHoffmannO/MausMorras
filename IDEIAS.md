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
| 1 | **Tela e controles mais jogáveis**, bons no celular (pedido) | Jogar com o dedo, sem caçar botão pequeno | médio |
| 2 | **Chefes com algo para você fazer**: aviso, barra de vida e escolhas na luta (pedido) | A luta vira um momento, não uma linha na crônica | médio |
| 3 | **Mais interações** com pessoas, cidades e lugares (pedido) | Quem joga age, não só assiste | médio |
| 4 | **Mapas novos**: outros tipos de masmorra e de região (pedido) | Lugares diferentes para descobrir | grande |
| 5 | **Clima**: chuva, neve e tempestade com efeito na colheita e na visão | O mapa muda mesmo quando nada de grave acontece | médio |
| 6 | **Bichos de caça** na mata (cervo, javali) | Mais vida no mapa e outra fonte de comida | médio |
| 7 | **Minas nas serras** com um ofício de minerador | As serras deixam de ser só obstáculo | médio |
| 8 | **Barcos e píer** no rio e nos lagos | Dá função ao rio | médio |

## Feitas

- Mapa com rio, pontes, estradas, praias, flores, ruínas com tesouro, estações, luzes à noite e mini-mapa.
- Tela mais limpa: topo curto, legenda no `?`, painéis que abrem e fecham.
- O mundo fica parado quando nenhuma tela está aberta.
- Decisões para você: refugiados, mercador, festa e resgate aparecem na tela; sem resposta, vale a opção prudente.
- Clicar numa notícia da crônica leva a câmera até o lugar, com um quadro piscando.
- Salão dos heróis: quem derruba um chefe ganha título, e os grandes mortos ficam lembrados.
- Mapa quase três vezes maior (600×400) com quatro cidades vizinhas que crescem, estradas, caravanas que trazem comida e tesouro, presente e pedido de ajuda. O mundo foi zerado por causa do tamanho novo.
- Progressão da cidade: biblioteca (aprendem mais depressa), estátua dos heróis (caravanas mais cheias), castelo (reino, com quatro torres), casas de pedra que aumentam a população, e a vila guarda tesouro para a próxima obra grande.

## Notas para o Daniel

- Depois do castelo a progressão acaba (por volta do dia 20 de um mundo novo). Falta decidir o que vem depois do reino: nova era, vassalagem das cidades vizinhas ou outra coisa.
