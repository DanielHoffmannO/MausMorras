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
| 1 | **Lobos em matilha**: lobos andam em bando de 3 a 6 com um líder (alfa), cercam a presa pelos lados, uivam para chamar o bando e fogem se o alfa cai; sozinho, o lobo é raro e covarde. Vale também para javalis (varas) e goblins (bandos) | Bichos que parecem ter cérebro | médio |
| 2 | **Mapa que muda**: fogo que se espalha pela mata e pelas casas (a chuva apaga, a água e o chão de pedra seguram), árvores que queimam e rebrotam, gelo que racha, lama na chuva, pontes que caem e se reconstroem, cinzas depois do incêndio | O terreno reage ao que acontece | grande |
| 3 | **Luta dinâmica**: em vez de só trocar golpes, os combatentes têm ações: investida (avança dois passos e bate mais forte), esquiva (chance de desviar e sair do lugar), empurrão (joga o inimigo para trás, para a lava, a água ou o fogo), escudo (reduz dano de frente) e golpe em área. Cada arma favorece uma ação. Fogo e armadilhas entram como parte da luta (jogar o inimigo no fogo). Depende em parte do mapa que muda | Lutas que se leem e dão o que torcer | grande |
| 4 | **Monstros de fora maiores**: chefes e monstros da mata ocupam 2x2 (ou 3x3) células no mapa, com desenho próprio e barra de vida acima; o tamanho segue a espécie (gigante 3x3, dragão 4x4, lobos continuam 1x1). Exige colisão por área e ajuste do desenho em mapa.js | Ameaça que se vê e dá medo | grande |
| 5 | **Magos do mal e mortos-vivos**: um mago sombrio (inimigo de fora ou das masmorras) levanta os monstros mortos como zumbis. O zumbi é mais fraco que em vida (vida e dano cerca de metade), lento, e ao morrer de novo solta saque (o dobro do item/ouro que o monstro original deixou, mais ossos). Matar o mago interrompe a reanimação. Pode ter cemitério onde mortos da vila também levantam se ninguém enterrar | Risco novo com recompensa; dá uso ao saque | grande |
| 6 | **Bardos e escritores**: dois ofícios. O bardo canta e levanta a moral ao redor, e compõe uma balada quando um guerreiro faz um feito (derrotar chefe, sobreviver à invasão). O escritor guarda esses feitos num livro na Biblioteca; cada herói ganha uma página de história (feitos, família, inimigos) que aparece na ficha e vira crônica. Com muitos livros a vila ganha prestígio (atrai peregrinos e imigrantes). Parte das ideias de linhagens já está em andamento | Guerreiros com história contada | médio |
| 7 | **Masmorra de lava** (vulcão com chefe e células próprias) | Segundo tema de masmorra, além do gelo | grande |
| 8 | **Casamentos, rivalidades e linhagens** que aparecem na crônica | Pessoas com história própria | médio |
| 9 | **Modo foto/replay**: resumo de cada dia e gráfico da vila | Ver a história do mundo | pequeno |
| 10 | **Acabamento visual**: símbolos do pântano mais claros, câmera sem faixa preta, cartão de diplomacia sem tapar alertas, legenda com gelo | Leitura melhor do mapa | pequeno |
| 11 | **Pesquisa nova** (arcos, aço) e oficinas que mudam o combate | Rumo de longo prazo à vila | médio |
| 12 | **Aliadas mandam reforços** em invasão e caravanas de cidades em guerra são suspensas | Diplomacia com consequência | médio |
| 13 | **Bichos de pesca e pesca em barco no mar/lagos de outras cidades** | Dá vida às outras cidades | médio |

## Feitas

- Rodadas 11-13: mais interações (diplomacia, templo, torre), caça, barcos e píer, pântanos e seus bichos, festas e pesquisa, guerras e missões, Gruta Gelada, acabamento de tela.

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
- Vulcão (masmorra E, três andares de cinzas, basalto e poças de lava que queimam quem pisa; diabretes, salamandras, golens e o Titã de Magma no fundo). Save antigo ganha o vulcão ao carregar.
- Minas nas serras e o ofício de minerador (frente mapas).
- HUD: avisos no mapa, ficha com barras, gaveta do painel no celular, noite mais legível (frente telas).

## Notas para o Daniel

- Depois do castelo a progressão acaba (por volta do dia 20 de um mundo novo). Falta decidir o que vem depois do reino: nova era, vassalagem das cidades vizinhas ou outra coisa.
  Propostas para escolher (nenhuma foi implementada):
  1. **Era do Império**: o reino pode conquistar ou fazer vassalas as cidades vizinhas (tributo em caravanas, exércitos, rebeliões). A vitória é dominar todas.
  2. **Grandes obras e legado**: obras como catedral, observatório e porto, cada uma com um benefício permanente; ao completar a última a vila vira uma "maravilha" e o mundo pode recomeçar com um herói herdado.
  3. **Crise crescente**: depois do reino, ondas de invasão e um segundo dragão ficam mais fortes a cada ano; o jogo vira sobreviver o máximo de anos e bater o recorde do mundo anterior.

- Pedido do Daniel (ideias 1 a 3 da fila): monstros de fora maiores, magos do mal que reanimam monstros como zumbis mais fracos que dá para matar e saquear, e bardos/escritores que contam a história dos guerreiros. Ele escreveu também "pogem aumentar" (entendido como "pode ampliar as ideias"; se era outra coisa, confirmar com ele). Sugestões de refinamento acima: tamanho por espécie, zumbis com metade da força e saque dobrado, livro na Biblioteca com página por herói.
- O Daniel confirmou: "pode ampliar as ideias". Pediu ainda lobos em matilha, mudanças no mapa (fogo) e luta mais dinâmica (empurrar, desviar, avançar). Ordem sugerida: lobos em matilha (pequeno de fazer, muito efeito), depois mapa que muda (fogo), depois luta dinâmica (usa o fogo), depois monstros maiores.
