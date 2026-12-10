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
| 1 | **Mapa maior com biomas (inspirado no Terraria)**: o mundo cresce e ganha regiões com clima, terreno, bichos e perigos próprios: floresta (a atual), neve e gelo (já há a gruta), deserto (areia, cactos, escorpiões, ruínas), selva (cipós, lama, cobras, templo antigo), oceano (já há mar/píer), campo de cogumelos brilhantes, terras corrompidas/carmesim (chão doente, monstros fortes, espalham devagar), terras sagradas, e camadas por baixo: subsolo, cavernas e submundo (já há vulcão). Cada bioma precisa de células novas (no fim do enum), mini-mapa/legenda e uma criatura própria. Cuidados: 600×400 já tem 240 mil células; dobrar a área pesa na memória (3,8 GB), no save e na rede (mapa inteiro ao trocar de andar), então o mapa vai por regiões e pedaços (só manda o que a câmera vê) e o save guarda só o que mudou. Mundo novo é aceitável (Daniel autorizou), mas o save antigo é copiado antes. | Mais mundo para explorar, cada região com um jeito de jogar | grande |
| 2 | **Mapa que muda**: fogo que se espalha pela mata e pelas casas (a chuva apaga, a água e o chão de pedra seguram), árvores que queimam e rebrotam, gelo que racha, lama na chuva, pontes que caem e se reconstroem, cinzas depois do incêndio | O terreno reage ao que acontece | grande |
| 3 | **Luta dinâmica**: em vez de só trocar golpes, os combatentes têm ações: investida (avança dois passos e bate mais forte), esquiva (chance de desviar e sair do lugar), empurrão (joga o inimigo para trás, para a lava, a água ou o fogo), escudo (reduz dano de frente) e golpe em área. Cada arma favorece uma ação. Fogo e armadilhas entram como parte da luta (jogar o inimigo no fogo). Depende em parte do mapa que muda | Lutas que se leem e dão o que torcer | grande |
| 4 | **Monstros de fora maiores**: chefes e monstros da mata ocupam 2x2 (ou 3x3) células no mapa, com desenho próprio e barra de vida acima; o tamanho segue a espécie (gigante 3x3, dragão 4x4, lobos continuam 1x1). Exige colisão por área e ajuste do desenho em mapa.js | Ameaça que se vê e dá medo | grande |
| 5 | **Magos do mal e mortos-vivos**: um mago sombrio (inimigo de fora ou das masmorras) levanta os monstros mortos como zumbis. O zumbi é mais fraco que em vida (vida e dano cerca de metade), lento, e ao morrer de novo solta saque (o dobro do item/ouro que o monstro original deixou, mais ossos). Matar o mago interrompe a reanimação. Pode ter cemitério onde mortos da vila também levantam se ninguém enterrar | Risco novo com recompensa; dá uso ao saque | grande |
| 6 | **Pesquisa nova** (arcos, aço) e oficinas que mudam o combate | Rumo de longo prazo à vila | médio |
| 7 | **Aliadas mandam reforços** em invasão e caravanas de cidades em guerra são suspensas | Diplomacia com consequência | médio |
| 8 | **Bichos de pesca e pesca em barco no mar/lagos de outras cidades** | Dá vida às outras cidades | médio |
| 10 | **Eventos do mundo (inspirados nos eventos do Terraria)**: dias especiais que mudam o jogo e aparecem na crônica e em aviso no mapa. Lua de sangue (noite vermelha, mais monstros, saque maior), exército de goblins (invasão em ondas com cerco), chuva de lodo (gosmas caem do céu), tempestade de areia (no deserto, some a visão), dia de vento (fogo corre mais, barcos mais rápidos), Deus da Tocha (tochas e fogueiras cobram risco), festa (já existe), chuva (já existe). Para depois do castelo (modo difícil): legião de gelo (invasão de bonecos de neve), lua de abóbora e lua gelada (ondas noturnas cada vez mais fortes, com prêmio), eclipse solar (de dia, monstros especiais), loucura marciana e eventos lunares (chefes finais). Cada evento tem aviso, duração, ondas e recompensa, e o mais difícil só liga depois do castelo. Pode usar luta dinâmica e fogo. | Dá ritmo e surpresa aos dias, e um desafio para depois do castelo | grande |
| 11 | **Menu do botão direito**: clicar com o botão direito no mapa abre um menu pequeno que muda conforme o que está embaixo. Em cima de um monstro ou chefe: mandar tropas (a expedição, o grupo selecionado ou os guerreiros mais perto), caçar, fúria de batalha, ver ficha. Em cima de um morador: selecionar, seguir, mudar ofício, conversar, mandar para o lugar. Em cima de construção: ver o que faz, reparar, demolir. Em chão vazio: mandar o grupo para lá, construir aqui (lista curta), pôr foco da vila, centrar câmera, marcar ponto. Em fogo: mandar apagar. No celular, toque longo faz o mesmo. O menu usa as mesmas ordens do painel lateral (nada novo na simulação), fecha com Esc/clique fora e não deixa a ação errada por engano (confirma o que gasta tesouro). | O mouse passa a ser a forma principal de dar ordens, sem abrir o painel | médio |
| 11 | **Acabamento visual 3** (da conferência do mapa novo): noite na tundra mais legível (neve e pinheiros com contraste, lagos distintos); deserto menos escuro; ruínas do deserto com desenho de ruína, não de grade com `%o`; mini-mapa no desktop não cobrir pontos do mapa (mover, encolher ou deixar arrastar); no celular, zoom, botão painel e alertas não esconderem casas (alertas viram faixa fina ou ícone); legenda do celular rolar até o fim; legenda do desktop menor/ao lado | Leitura melhor do mapa grande | pequeno |
| 12 | **Peso nas escolhas do cartão de decisão**: hoje o cartão (refugiados, mercador, festa, resgate, dragão…) mostra só as opções. Ao passar o mouse (ou tocar e segurar no celular) em cada opção abre uma dica com o que ela custa e o que pode render: tesouro, comida, moral, risco (barra de risco baixo/médio/alto), quem se arrisca e o que acontece se não responder. Dentro do cartão, uma linha de aviso com o peso da decisão (ex.: 'decisão grave: pode custar vidas', 'decisão barata'), cor por gravidade e a opção prudente marcada. Depois da escolha, a crônica lembra a consequência. Sem mudar as regras, só mostrar melhor o que já existe. | Escolher com consciência, não no escuro | pequeno |
| 13 | **Moral, raiva e motivação** (economia do ânimo): cada morador tem humor (de animado a revoltado) e a vila tem um humor médio. Sobe com festa, comida farta, vitórias, bardos, casas boas, templo, descanso, família; desce com fome, morte de conhecidos, invasões, derrotas, racionamento e jornada dupla, tesouro vazio, casa queimada, muito trabalho. Humor alto: trabalha e luta melhor (mais carga, golpe forte, aprende rápido), mais casamentos e filhos. Humor baixo: rende menos, briga (rivalidades, fofoca), foge de expedição, pode abandonar o ofício; raiva muito alta vira greve, protesto ou revolta (decisão para você: ceder, negociar ou reprimir) e, no extremo, gente que larga a vila. Aparece na ficha (rosto/cor, o que anda pesando), numa barra do humor da vila e no gráfico da história; decretos e festas passam a ter o efeito de ânimo que já parecem ter. Começa simples (um número por morador e um da vila, poucas causas) e cresce depois. | Dá peso humano às decisões e um equilíbrio novo entre produzir e cuidar da gente | grande |

## Feitas

- Rodada 14-15: lobos em matilha com alfa, fogo que se espalha (chuva apaga, casas reconstruídas), bardos e escritores (baladas, livros, prestígio), vulcão de lava, casamentos e rivalidades, replay da história, acabamento visual.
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
