# Plano: um mundo bem maior, que cresce aos poucos

Pedido do Daniel: aumentar o mundo bastante, para a vila ir expandindo o mapa gradativamente, caçando recurso.
Este arquivo tem as **medidas reais** (feitas no próprio servidor, em container com limite de memória), o **limite seguro** de hoje e o **desenho por regiões** para passar dele, com os passos em ordem. Nada do desenho foi implementado: só as medições (ferramenta `MM_MEDIR_MUNDO`, ver o fim) e este plano.

## Resumo em cinco linhas
1. Hoje o mundo da superfície é 1000x700 (700 mil células) e já tem soluços: em 1 ciclo a cada 100 o mundo demora uns 100 ms, e salvar trava o mundo por 1,2 s.
2. O custo de CPU cresce **junto com a área** (média: uns 10 ms por ciclo a cada milhão de células) e os soluços crescem igual. A RAM não é o primeiro limite: 3000x2000 usa 650 MB. O que não cabe é o **tempo**.
3. **Limite seguro sem mudar o código: não passar de uns 1,2 milhão de células** (por exemplo 1200x1000 ou 1400x850). 1500x1000 funciona, mas com travadas de 0,4 s; acima disso não é jogável no Rock Pi.
4. Para ir muito além (3000x2000, 4000x2800 ou mais) o caminho é o mundo por **pedaços de 64x64**: só existe (e só é simulado, salvo e mandado ao navegador) o que está perto de gente. O tamanho "total" deixa de importar; o que limita é quantos pedaços estão vivos ao mesmo tempo.
5. Dá para fazer **sem resetar o mundo**: o mapa de hoje vira os pedaços do centro e o resto nasce em volta, conforme a vila chega perto.

## Como medi
- Ferramenta nova: `MM_MEDIR_MUNDO=LARGURAxALTURA[,ciclos_de_aquecimento] dotnet Mausmorras.Testes.dll 1` (arquivo `src/Mausmorras.Testes/Estrutura/Teste.MedirMundo.cs`). Gera o mundo, roda 3000 ciclos de aquecimento (a população cresce), mede 1500 ciclos (um a um, com relógio), salva, comprime, carrega e monta o mapa completo da rede, imprimindo as linhas `MUNDO ...`.
- Rodei dentro de `docker run --memory=1400m --memory-swap=1400m --cpus=2` (um tamanho por vez, com `flock /tmp/mm-teste.lock`), com o servidor real no ar e a máquina carregada (load médio perto de 7 em 6 núcleos). Então os milissegundos abaixo são **pessimistas**: numa máquina livre devem sair melhores, mas a proporção entre os tamanhos vale.
- Pior caso realista: habitantes 160 a 181 (a população do teste cresce de 150 até uns 180 em 4500 ciclos, o que é o normal do jogo hoje; não forcei mais gente). Semente fixa 11, só a superfície muda de tamanho (as cavernas são sempre 240x160).
- Memória "residente" é a do processo (RSS) no fim; "gerenciada" é a do .NET depois de coletar lixo.

## Tabela de medidas

| | 1000x700 (hoje) | 1500x1000 | 2000x1400 | 3000x2000 | 4000x2800 |
|---|---|---|---|---|---|
| células | 0,7 M | 1,5 M | 2,8 M | 6 M | 11,2 M |
| tempo de gerar | 6,7 s | 10,9 s | 19,1 s | 45,9 s | **não rodei** (estim. ~90 s) |
| RAM do processo (residente, depois dos ciclos) | 113 MB | 166 MB | 279 MB | 568 MB | estim. ~1,1 GB |
| RAM do processo (pico, no fim) | 157 MB | 238 MB | 382 MB | 659 MB | estim. ~1,2 GB |
| RAM .NET (gerenciada, depois dos ciclos) | 45 MB | 91 MB | 163 MB | 339 MB | estim. ~650 MB |
| ciclo médio | 6,1 ms | 16,8 ms | 24,2 ms | 66,7 ms | estim. ~125 ms |
| ciclo p99 (1 em 100 é pior que isto) | 104 ms | 377 ms | 590 ms | 1344 ms | estim. ~2,5 s |
| pior ciclo | 409 ms | 1009 ms | 1906 ms | 4526 ms | estim. 8 s |
| save cru | 5,4 MB | 9,1 MB | 15,0 MB | 29,6 MB | estim. 55 MB |
| save compactado (gz) | 549 KB | 797 KB | 1,2 MB | 2,2 MB | estim. 4 MB |
| salvar (mundo travado) | 1,2 s | 0,9 s | 1,2 s | 3,7 s | estim. 7 s |
| gzip do save | 29 ms | 44 ms | 81 ms | 163 ms | |
| carregar o save | 0,6 s | 1,1 s | 2,2 s | 4,3 s | estim. 9 s |
| mapa completo na rede, JSON cru | 982 KB | 2,0 MB | 3,7 MB | 7,9 MB | estim. 15 MB |
| mapa completo na rede, comprimido | 225 KB | 449 KB | 813 KB | 1,7 MB | estim. 3,3 MB |
| montar o quadro com mapa (servidor) | 291 ms | 271 ms | 411 ms | 479 ms | |
| quadro comum (sem mapa), cru | 17 KB | 18 KB | 19 KB | 23 KB | |

Observações:
- **4000x2800 não foi rodado de propósito.** A memória livre do servidor na hora era de uns 700 MB (os outros containers do projeto estão no ar e já há swap em uso); a extrapolação dá mais de 1 GB só para o mundo. Pelo combinado, não forcei: **não cabe**, nem em RAM (sobrariam uns 2,5 GB para tudo o mais, que já usa 3 GB dos 3,8 GB) nem em tempo (ciclo médio perto de 125 ms, estourando o intervalo de 150 ms entre ciclos).
- Os valores "estim." são a continuação das curvas medidas (que são quase retas por área): ~190 B por célula no pico, ~10 ms por ciclo por milhão de células.
- O processo em produção hoje tem uns 79 MB porque o mundo fica parado sem ninguém olhando; com o mundo acordado já é a coluna 1000x700 (uns 110 a 160 MB).

## O que as medidas dizem
1. **Tempo de CPU é o limite.** O ciclo médio sobe quase em linha reta com a área (8,7 → 11,2 → 8,6 → 11,1 ms por milhão de células). O que dói são os **soluços** (p99 e pior): crescem com a área também e vêm das buscas que varrem o mapa inteiro (campos de distância de comida, madeira, minério, fronteira etc.; ver `Andar.cs` e `ManterCampos`) e das varreduras diárias (`DesgastarVila`). Com 150 ms por ciclo na velocidade 1, já em 1500x1000 um ciclo em 100 passa de 2 ciclos de atraso; nas velocidades maiores é pior.
2. **Salvar trava o mundo.** `Salvar()` roda dentro da trava da simulação e leva 1,2 s hoje (3,7 s em 3000x2000), a cada 2 minutos, com todo mundo vendo o jogo congelar.
3. **Mandar o mapa pela rede custa** 225 KB (hoje) a 1,7 MB (3000x2000) comprimidos por navegador, mais 0,3 a 0,5 s para montar o quadro (dentro da trava) e uma varredura do mapa inteiro a cada 2 s por navegador só para ver se algo mudou. Em wifi limitado, 1,7 MB repetido (e o servidor reenvia o mapa inteiro se mais de 4000 células mudarem de uma vez) é feio.
4. **RAM**: ~190 B por célula no pico. Cada campo de distância (um `int` por célula, para cada tipo de alvo) é o maior consumidor depois do próprio mapa. Até 2000x1400 (380 MB) cabe com folga; 3000x2000 (660 MB) cabe só se nada mais crescer; 4000x2800 não cabe.
5. Carregar também varre o mapa inteiro (4,3 s em 3000x2000): o reinício do container ficaria lento.

## Limite seguro (sem mudar o código)
- **Confortável, sem mexer em nada: 1000x700 (hoje).** Tem soluços de ~100 ms, aceitáveis.
- **Teto seguro: uns 1,2 milhão de células (ex.: 1200x1000).** Estimativa por interpolação: ciclo médio ~12 ms, p99 ~250 ms, save ~0,9 s, mapa na rede ~350 KB, RAM ~210 MB. Não medi esse tamanho exato.
- 1500x1000 (medido) **roda mas não recomendo**: p99 de 377 ms e pior de 1 s significam travadas visíveis e o save/carregar já passam de 1 s.
- Acima de 2000x1400 (**2,8 M**) não é jogável: p99 acima de meio segundo, pior ciclo de quase 2 s; 3000x2000 trava até 4,5 s; 4000x2800 não cabe.
- Conclusão: só aumentar o número `LarguraPadrao`/`AlturaPadrao` **não** serve para o "mundo grande de verdade". Para crescer sem parar é preciso o desenho por regiões abaixo. E crescer o número também reiniciaria o mundo (o save atual é de um mapa de tamanho fixo).

## Desenho: mundo em pedaços (regiões)

### Ideia central
O mundo é uma grade de **pedaços de 64x64 células** (4096 células; o mapa de hoje vira uns 16x11 pedaços). Cada pedaço está em um de quatro estados:
- **inexistente**: ninguém chegou perto, não ocupa RAM, nem disco, nem rede. Um habitante olhando para lá vê "névoa" (a fronteira que as expedições já procuram).
- **gerado** (vivo): o terreno existe na RAM e pode ser simulado.
- **ativo**: gerado **e** perto de gente, de uma mina, de uma estrada ou de uma expedição. Só os pedaços ativos entram na simulação cara (campos de distância, monstros, fogo, clima local).
- **frio**: gerado, mas longe de tudo; fica gravado no disco e sai da RAM (volta quando alguém chega). Terreno parado, sem monstro andando.

### 1. Terreno sob demanda, determinístico
- Cada pedaço nasce de uma **semente derivada da semente do mundo e das coordenadas do pedaço** (um hash tipo SplitMix de `semente, cx, cy`). O mesmo pedaço gera sempre igual, mesmo se for gerado em ordem diferente, e mesmo depois de reiniciar.
- Relevo e bioma vêm de **ruído que depende só das coordenadas globais** (ruído de valor/Perlin com a semente do mundo), então a fronteira entre dois pedaços emenda sozinha, sem olhar para o vizinho. Coisas maiores que um pedaço (lago grande, serra, rio, estrada entre cidades) ganham "macro-regiões" de 256x256 com a própria semente, que decidem **onde** ficam, e cada pedaço só desenha a sua parte.
- Cada pedaço traz o seu quinhão de recursos (árvores, minério, ruínas, bocas de masmorra, covis de monstros) por **densidade** (hoje é por contagem fixa via `PorArea`/`PorBicho`), com sorteio da mesma semente. É aqui que "caçar recurso para expandir" acontece: pedaços mais longe têm mais minério e mais monstro (anel de dificuldade por distância da praça).
- Custo de gerar um pedaço: milissegundos (hoje 6,7 s é por 700 mil células, e a maior parte é rota de estrada e cidades, que passam a ser feitas por macro-região só quando chega perto). Gerar no máximo 1 pedaço por ciclo, para não gerar soluço.
- Cidades e masmorras: continuam como hoje no mapa central (entram como pedaços já gerados no save). As novas surgem por macro-região, nunca criadas num pedaço que já tem gente.

### 2. Simular só o que está perto
- Hoje a simulação vê o mapa inteiro: campos de distância por tipo de alvo (um `int` por célula, refeitos por varredura completa), `DesgastarVila` diário, `_pisadas`, fogo. No novo desenho cada um desses guarda dados **por pedaço ativo** (ou uma janela de pedaços ativos), e a varredura passa a ser da janela (por exemplo 5x5 pedaços ao redor de cada foco), não do mundo.
- Os "focos" são: a praça e as casas, cada mina/serraria/fazenda, as estradas, cada expedição e cada monstro de chefe. Pedaço ativo = a menos de 2 pedaços de algum foco. O resto fica frio.
- Monstros em pedaço frio **não andam**; ao esfriar, guarda-se só a lista deles no pedaço (e, ao acordar, eles voltam do ponto onde estavam). Invasões e clima vêm de fora para dentro como hoje.
- Efeito: o custo do ciclo passa a depender do número de pedaços ativos (algumas dezenas), não do tamanho do mundo. Medimos ~10 ms por milhão de células ativas: 40 pedaços ativos = 164 mil células = ~2 ms.

### 3. Salvar só o que existe e mudou
- O save de hoje (um bloco só) fica como está para o que já existe: o mapa atual entra como "região central" e continua carregando de saves antigos.
- Pedaços novos vão para um módulo de save novo (`[ModuloSalvo("pedacos")]`, ver `ARQUITETURA.md`) com **um registro por pedaço gerado**: 2 bytes por célula (tipo + explorado), a lista dos monstros/objetos do pedaço e um marcador de "alterado". Em gz isso é ~1 KB por pedaço. 300 pedaços gerados = ~300 KB de save, contra 2,2 MB de um 3000x2000 inteiro.
- Salvar passa a **copiar só os pedaços sujos** para fora da trava e gravar em segundo plano. (Isso, aliás, já resolve o travão de 1,2 s de hoje e é o passo 1 abaixo.)
- Pedaço que ninguém mexeu e que é só terreno nunca precisa ir ao save: pode ser regerado pela semente. Só vai o que foi alterado (casa, plantação, trilha, monstro morto, explorado).

### 4. Rede: só os pedaços que o navegador vê
- Hoje o navegador recebe o mapa inteiro (225 KB a 1,7 MB comprimidos) e a cada 2 s o servidor varre o mapa para achar o que mudou.
- No novo desenho o navegador manda "estou olhando em (x,y), zoom z"; o servidor responde com os **pedaços que cobrem a tela mais uma margem** (uns 4 a 9 pedaços de 4 KB crus, ~1 KB comprimidos cada) e depois só as mudanças por pedaço (marcador de sujo por pedaço, sem varredura). Pedaço já entregue e inalterado não é reenviado.
- O minimapa deixa de ser o mapa inteiro: vira um resumo (1 byte por bloco de 8x8, só dos pedaços gerados), uns poucos KB mesmo num mundo enorme.
- O quadro comum (17 a 23 KB crus, quase igual em todos os tamanhos) continua como hoje, filtrando gente e monstros pela janela visível.

### 5. Coordenadas e compatibilidade (sem resetar)
- O mapa atual (1000x700) vira os pedaços de (0,0) a (15,10), **sem mudar nenhuma coordenada** de quem já existe (casas, habitantes, bocas de masmorra, `Chegada`). Para o mundo crescer para "cima e para a esquerda" as coordenadas passam a aceitar valores negativos (o índice do pedaço usa divisão que arredonda para baixo). A praça fica onde está.
- Save antigo (sem módulo `pedacos`) carrega como hoje e vira pedaços na carga. Save novo guarda o tamanho do mapa central e a lista de pedaços. Teste obrigatório: carregar o save de referência (`src/Mausmorras.Testes/Persistencia/referencia/`) e um save real copiado do volume, rodar N ciclos e conferir que volta igual.
- Mundo com **teto lógico**, por exemplo 8192x8192 células (128x128 pedaços): nunca ilimitado.

### 6. Limites de segurança do próprio desenho
- **Teto de pedaços vivos na RAM** (ex.: 400 pedaços = 1,6 M células, uns 300 MB no pior caso); ao passar, os pedaços frios mais antigos saem da RAM (já estão no disco).
- **Teto de pedaços gerados no total** (ex.: 3000 = 12 M células, ~3 MB de save gz); acima disso a fronteira para de abrir até o Daniel aumentar o teto.
- Geração e ativação com orçamento por ciclo (1 pedaço gerado, até 2 pedaços acordados por ciclo) para que o p99 não suba.
- Métricas no quadro/log: pedaços gerados/ativos/frios, ms por ciclo, ms do save, KB enviados por navegador. Prova de teste que mede isso com um mundo de 200 pedaços.

## Passos, na ordem, com esforço
Esforço em "rodadas" de um sub-agente de código (uma rodada = uma entrega testada, 1 a 3 commits). Cada passo é entregável sozinho, **não reseta o mundo** e pode parar ali.

| # | Passo | Esforço | O que ganha |
|---|---|---|---|
| 0 | Este plano e a ferramenta de medição | feito | números |
| 1 | **Salvar fora da trava** (copiar o estado e serializar/gravar em segundo plano) e **mapa para a rede só por mudanças** (marcador de sujo por pedaço de 64x64 em vez de varrer o mapa a cada 2 s por navegador). Não muda o formato do save nem do mapa. | 1 rodada, risco baixo | acaba o congelamento de 1,2 s; tira ~10 a 60 ms de varredura por navegador; já dá folga para ir a ~1,2 M células |
| 2 | **Acesso ao mapa por pedaços** (`MapaEmPedacos` com a mesma interface do `MapaDaMasmorra`; buscas e varreduras passam a iterar pedaços). Mesmo comportamento, mesmo mapa, mesmo save; só muda a forma de guardar. Hoje 11 pontos usam os vetores planos (`Passavel`, `Celulas`) e ~60 usam `Largura`/`Altura`/`LarguraDaVila`. | 2 a 3 rodadas, **risco médio** (é o passo mais invasivo; prova: o save de referência e o real voltam byte a byte iguais) | prepara tudo; ainda sem ganho visível |
| 3 | **Campos de distância e varreduras por janela de pedaços ativos** (`Andar.cs`, `ManterCampos`, `DesgastarVila`, `Faxina`, fogo, `_pisadas`) | 2 rodadas, risco médio | custo do ciclo passa a depender dos pedaços ativos: tira os soluços do mundo atual também |
| 4 | **Rede em pedaços**: cliente pede/recebe pedaços visíveis, minimapa resumido (`js/mapa/mapa.js`, `Rede/Quadro/`, `Web/Rotas/JogoWebSocket.cs`) | 2 rodadas (servidor e cliente), risco médio | mapa grande não pesa mais; wifi fraco aguenta |
| 5 | **Save por pedaço** como módulo `pedacos` (só gerados/alterados), pedaço frio vai para disco | 1 a 2 rodadas, risco médio | save pequeno, carregar rápido, RAM controlada |
| 6 | **Geração sob demanda** de pedaços novos em volta (fronteira que cresce em faixas ao redor do mapa atual), semente por pedaço, recursos por densidade, anel de dificuldade; expedições e `Alvo.Fronteira` ligados à geração | 2 rodadas, risco médio | o mapa cresce de verdade, sem resetar; é aqui que o Daniel vê o "expandir caçando recurso" |
| 7 | Cidades/masmorras/rios/estradas por macro-região, estradas entre postos distantes, balanceamento de monstros por distância | 2 a 3 rodadas, risco baixo a médio | conteúdo do mundo novo |
| 8 | Limites, métricas e prova de carga (200 pedaços gerados, 40 ativos) no Rock Pi | 1 rodada | confirma que o teto vale em hardware real |

Ordem sugerida de risco: 1 (ganha logo e destrava o resto), depois 2 e 3 juntos no mesmo mapa antigo (sem mudar o jogo), 4 e 5 (só infraestrutura), e **só no 6** o mundo começa a crescer. Assim cada entrega pode ser testada com o mundo atual como é hoje, e se algo der errado dá para parar sem perder nada. O passo 6 pode vir antes do 7 e do 8 e já entrega o que foi pedido.

### O que seria pequeno e seguro de fazer logo
O passo 1 (salvar fora da trava + mudanças por pedaço na rede) é pequeno e seguro e ajuda mesmo sem o mundo grande. **Não implementei agora**, como pedido: a próxima rodada começa por ele.

## Riscos e pontos de atenção
- Muita lógica usa contagens fixas por tamanho de mapa (`Escala`, `PorArea`, `PorBicho`, `_pisadas[LarguraDaVila * AlturaDaVila]`, `Cidades` com margem fixa, `Combate` com limites no mapa). Cada uma precisa virar "por densidade, por pedaço".
- Pedaços novos mudam o equilíbrio (mais comida e minério à mão podem quebrar a dificuldade): usar anéis de dificuldade e testar com `--teste 12000`.
- Um monstro/habitante que atravessa a borda entre pedaço ativo e frio: regra simples, **quem pisa num pedaço frio o acorda**.
- Save: nunca renumerar enums, módulo novo com padrão para save antigo; testar `MM_CARREGAR_SAVE` com o save real antes de publicar.
- Clima, fogo e guerras ainda assumem o mapa todo; começar tratando-os só nos pedaços ativos.
- A geração do mundo atual (6,7 s) acontece só em mundo novo; o mundo existente nunca a repete, então não pesa.

## Como repetir as medidas
```
docker build -f Dockerfile.web --target provas -t mm-medir:plano .
docker run --rm --memory=1400m --memory-swap=1400m --cpus=2 -e MM_MEDIR_MUNDO=2000x1400 mm-medir:plano dotnet /app-teste/Mausmorras.Testes.dll 1
```
(Um tamanho por vez, com `flock /tmp/mm-teste.lock`, e conferindo `/proc/loadavg` e `free -m` antes. Passe `LARGURAxALTURA,AQUECIMENTO` para mudar os ciclos de aquecimento.)
