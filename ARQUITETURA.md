# Como o MausMorras está organizado

**Um jogo, dois clientes.** Quatro projetos em `src/`:
- `Mausmorras.Nucleo`: o mapa (`Mapa/`: `MapaDaMasmorra`, `TipoDeCelula`, `Posicao`) e os geradores de terreno (`Geracao/`). Os geradores ainda criam `Itens/` (catálogo de equipamentos) porque sortear itens consome o mesmo gerador de números aleatórios: tirar isso mudaria os mundos novos gerados com a mesma semente.
- `Mausmorras.Jogo`: **o jogo**. A simulação (`Simulacao/`), o quadro (`Quadro.cs`, `Quadro/`), o relógio com os comandos do jogador (`Relogio.cs`), o que cada cliente de rede vê (`Visao.cs`, `Mapas.cs`) e as provas (`Testes/`). Sem ASP.NET e sem terminal: `Relogio` é uma classe comum (`Rodar` dá corda, `Executar` obedece, `Fotografar` tira o quadro).
- `Mausmorras.Web`: cliente 1, fino: `Program.cs` (WebSocket, arquivos estáticos) e `wwwroot/`. Só liga o `Relogio` ao servidor.
- `Mausmorras.Aplicativo`: cliente 2, o terminal. Usa o mesmo `Relogio` (em processo) ou o WebSocket do servidor web (`--servidor`), lê o mesmo quadro em JSON e manda os mesmos comandos em JSON. Não tem regra de jogo. Os símbolos e cores das células vêm dos mesmos `wwwroot/js/dados/*.js` (embutidos no programa na compilação).

Toda novidade de simulação (um `Mundo.Assunto.cs`, um campo do quadro, um comando) chega aos dois clientes; o que muda por cliente é só a apresentação (HUD no navegador, `Interface*.cs` no terminal).

A regra de ouro: **assunto novo = arquivos novos**. Quase nada se acrescenta mais numa lista central; o que ainda é lista central está na última seção.

## Mapa dos módulos (arquivo → assunto), em `src/Mausmorras.Jogo`
- `Simulacao/Mundo.*.cs`: uma classe `Mundo` dividida por assunto. `Mundo.cs` tem o ciclo (`Avancar`); o resto é um assunto por arquivo.
  - mapa e bioma: `Geracao`, `Paisagem`, `Biomas`, `Corrupcao`, `Andar.cs` (campos de distância das buscas)
  - gente: `Habitantes`, `Movimento`, `Oficios`, `Familia`, `Familias`, `Idade`, `Trabalho`, `Letras`
  - combate e chefes: `Combate`, `Luta`, `Chefes`, `Herois`, `Magos`, `Bandos`, `Corpos`, `Caca`, `Pantano`, `Monstro.cs`
  - vila e cidades: `Sociedade`, `Obras`, `Cidades`, `Decisoes`, `Decretos`, `Comandos`, `Guerras`, `Festas`, `Tesouro`, `Barcos`
  - masmorras especiais: `Gelo`, `Lava`; fogo e clima: `Fogo`, `Clima`, `Desastres`, `Faxina`, `Tempo`, `Eventos`
  - `Cronica`, `Historia`, `Persistencia` (o save, ver abaixo), `Extras` (como um módulo guarda estado no save)
  - `Tipos.cs`: os enums `Especie` e `Alvo`.
- Relógio e rede: `Relogio.cs` (dá corda no mundo, grava o save e executa os comandos do jogador), `Visao.cs` (o que cada navegador vê), `Quadro.cs` (o que vai pela rede) e `Quadro/Quadro.*.cs` (campos de módulos). Em `Mausmorras.Web`: `Program.cs` (WebSocket e os dois endpoints de montagem).
- Terminal (`src/Mausmorras.Aplicativo`): `Fonte.cs` (de onde vem o quadro: `FonteLocal` em processo ou `FonteRemota` por WebSocket), `Interface*.cs` (teclas, menu de ordens do ponto sob o cursor, desenho), `Tela.cs` (grade de texto em memória, imprime como texto puro ou ANSI), `Dados.cs` (lê os js de dados do navegador), `Provas.cs` (`--teste`).
- Página (em `src/Mausmorras.Web`): `wwwroot/index.html` (só a marcação), `estilo.css`, `js/*.js` (scripts clássicos em ordem: dados, estado, rede, painel, mapa, controles, clima, principal).
  - `wwwroot/js/dados/*.js`: uma célula ou monstro por linha, um arquivo por módulo (entregues juntos em `/dados-modulos.js`).
  - `wwwroot/legenda/*.html`: um trecho da legenda por assunto (entregues juntos em `/legenda.html`).
- Testes (em `Mausmorras.Jogo`): `Testes/Teste.*.cs` (um arquivo por assunto). `Testes/referencia/` tem um save pequeno de antes dos módulos de save.
- `Nucleo/Mapa/TipoDeCelula.cs`: o enum das células (compartilhado: o mapa vive no Nucleo).

## Como rodar o teste
`docker build -f Dockerfile.web --target teste --build-arg CICLOS=N .` (confira `/proc/loadavg` e use `flock /tmp/mm-teste.lock`). Roda a simulação (`Mausmorras.Web.dll --teste N`) e depois as provas do terminal (`Mausmorras.Aplicativo.dll --teste`).
Ferramentas, por variável de ambiente numa imagem já construída (`docker build --target build -t x .`):
- `MM_CARREGAR_SAVE=/pasta/mundo.json.gz dotnet /app/Mausmorras.Web.dll --teste N`: carrega um save real (copie do volume, nunca monte o volume para escrita), roda N ciclos e confere que o save volta igual.
- `MM_GERAR_REFERENCIA=/pasta dotnet /app/Mausmorras.Web.dll --teste 1`: grava um save de referência novo (só se o formato mudar de propósito).

## Como acrescentar...

### uma espécie de monstro
1. Declare no fim do enum `Especie` (`Simulacao/Tipos.cs`) com o **número explícito**, dentro do seu bloco (ver "Faixas" abaixo). Nunca renumere (o número vai no save e na rede).
2. Crie a linha no seu arquivo de dados: `wwwroot/js/dados/NN-seuassunto.js`, `monstro(NUMERO, 'símbolo', '#cor', 'nome');`.
3. O tamanho do corpo (2x2, 3x3...) fica onde as outras espécies grandes ficam (`Mundo.Corpos.cs`).
4. A prova `enums` falha se o número repetir ou se faltar a linha no cliente.

### uma célula
1. Declare no fim de `TipoDeCelula` (`Nucleo/Mapa/TipoDeCelula.cs`) com número explícito no seu bloco. O número vai no save (um byte por célula).
2. Uma linha em `wwwroot/js/dados/NN-seuassunto.js`: `celula(NUMERO, 'símbolo', '#cor', 'Nome', {fundo: '#...', mini: '#...', luz: true});` (fundo, mini e luz são opcionais).
3. Cores por estação ficam em `CLIMAS` no `dados.js` (raro).

### uma prova (teste)
Crie `Testes/Teste.Assunto.cs` com `static partial class Teste`, e um método estático marcado `[Prova(ordem, "nome")]`, sem parâmetro ou com `Mundo mundo` (o mundo compartilhado, que já tem uns 150 dias). Nenhum outro arquivo muda: as provas são descobertas sozinhas e rodam em ordem crescente do número. Faixas de ordem: 1-9 conferências de estrutura (enums, quadro); 10-210 as provas históricas; **300 a 8999 provas novas (escolha um número alto e único; empate se resolve pelo nome)**; 9000 é o save final (sempre por último). Use `throw new Exception("assunto: o que faltou")`. Para provar "save antigo carrega" use `SemModulo(json, "modulo")` (em `Teste.Extras.cs`).

### um campo de save (sem mexer no record `Salvo`)
Veja `Simulacao/Mundo.Extras.cs`. No arquivo do seu módulo (`Mundo.SeuAssunto.cs`):
```csharp
private sealed record SeuAssuntoSalvo(int Contagem, long Ate);

[ModuloSalvo("seuassunto")]
private SeuAssuntoSalvo GravarSeuAssunto() => new(_contagem, _ate);

[ModuloSalvo("seuassunto")]
private void CarregarSeuAssunto(JsonElement? dados, Salvo legado)
{
    var s = LerExtra<SeuAssuntoSalvo>(dados) ?? new SeuAssuntoSalvo(0, 0); // save sem o módulo: valor padrão
    (_contagem, _ate) = (s.Contagem, s.Ate);
}
```
O save passa a ter `Extras.seuassunto`. Não mexa em `Mundo.Persistencia.cs` (nem em `Salvo`, nem em `Salvar`/`Carregar`). Save antigo (sem a chave) chega com `dados == null`: ponha o valor padrão. Se o campo já existia solto no `Salvo` (só os módulos migrados: eventos, corrupção, magos), o `legado` ainda os traz; módulo novo ignora `legado`. O que deriva do mapa (fogo, bandos) não precisa guardar nada. Carregar roda depois do mapa, dos andares e dos habitantes estarem de pé, e antes de `ReconhecerBiomas`; quem precisa de outra ordem faz o ajuste no fim do seu `Carregar...`.
Formato: os campos antigos do `Salvo` ficam congelados. Os módulos migrados (`eventos`, `corrupcao`, `magos`) agora gravam só em `Extras` e deixam os campos antigos nulos; save antigo com eles soltos continua carregando (testado em `Teste.Extras.cs` e `Teste.Referencia.cs`).

### um campo novo no quadro da rede
Arquivo novo `Quadro/Quadro.SeuAssunto.cs`: `[CampoDoQuadro("seucampo")] private static object? SeuCampo(Mundo mundo, int andar, bool completo) => ...;`. No navegador vira `estado.seucampo`. Não mexa em `Quadro.cs`.

### uma linha de legenda
Arquivo novo `wwwroot/legenda/NN-seuassunto.html`: um item por linha, `<span style="color:#cor">X</span> nome ·`, e `<br>` no fim do trecho. A ordem na janela é a ordem do nome do arquivo (10-... gente, 20-... terrenos, 70-... eventos, 85-... luta, 90-... teclas). Não mexa em `index.html`.

### um efeito visual
- Da luta (clarão, seta): o servidor cria o efeito em `Mundo.Luta.cs` com um número de tipo; o cliente desenha pelo índice em `EFEITOS` (`dados.js`, última linha da lista, ainda é lista por posição: combine o número no pedido).
- Do clima/ambiente: arquivo novo `wwwroot/js/clima-seuassunto.js` não é descoberto sozinho ainda; hoje as funções entram em `js/clima.js` (um bloco por assunto, no fim).

## Faixas (números reservados por módulo)
Enums guardam número explícito. Regras:
- Número que já existe nunca muda. Número novo nunca repete (a prova `enums` pega).
- `Especie`: 0-31 já usados (fechado). Blocos de 8 para módulo novo: 32-39, 40-47, 48-55, ... O coordenador dá o bloco no pedido ao sub-agente. 100 e mais: variantes só do cliente (100 = lobo alfa), nunca espécie.
- `TipoDeCelula`: 0-79 já usados (fechado). Blocos de 8: 80-87, 88-95, ... até 254. Nunca use 255 (célula não explorada).
- `Alvo` (campos de distância): 0-31 usados e reservados; módulo novo usa blocos de 4 a partir de 32.
- Ordem das provas: ver acima.
- Quem acrescenta um valor num bloco escreve o número na linha do enum e na linha de `js/dados/`.

## Regras para sub-agentes
1. Antes de começar, o coordenador lhe dá o **assunto** (nome do módulo), os **blocos de números** (espécie, célula) e o **número de ordem** da prova. Use só esses.
2. Crie arquivos novos: `Simulacao/Mundo.SeuAssunto.cs`, `Quadro/Quadro.SeuAssunto.cs`, `Testes/Teste.SeuAssunto.cs`, `wwwroot/js/dados/NN-seuassunto.js`, `wwwroot/legenda/NN-seuassunto.html`. Não edite os arquivos grandes para guardar o que é seu.
3. Pode editar arquivos de outros assuntos só para o ponto de ligação (uma chamada no ciclo, um `case` num comando). Ligação de uma linha, commit pequeno.
4. Não mexa em `Mundo.Persistencia.cs`, `Salvo`, `Quadro.cs`, `index.html` nem na lista de provas: não há mais motivo.
5. Não renumere enum, não troque a ordem de nada que vai no save.
6. Commit de uma linha "área: descrição", teste verde antes de entregar.

## Onde as frentes ainda se esbarram
- `Relogio.Executar`: todo comando novo do jogador é um `case` aqui (ainda lista central). O terminal manda o mesmo json, então um comando novo só precisa de um item no menu em `Aplicativo/Interface.Ordens.cs` (e de nada se o terminal não precisar dele).
- `Mundo.cs` (`Avancar`) e `Mundo.Tempo.cs`: ganchos do ciclo e do dia (uma linha cada, mas no mesmo lugar).
- `wwwroot/js/painel.js` e `clima.js`: painel e clima ainda são arquivos únicos.
- `dados.js`: `OFICIOS`, `PRESAS`, `EFEITOS`, `CLIMAS`, `MODOS`, `PODERES` ainda são listas por posição.
- Enums `Oficio`, `Caca`, `Bioma`, `Estacao` continuam com valores implícitos (acrescentar só no fim); os que vão no save ou na rede devem ganhar número explícito quando alguém mexer neles.
- Campos antigos do `Salvo` (congelados) e seus restauradores no construtor de `Mundo`; migrar os outros módulos para `Extras` é opcional e pode ser feito um a um.
- O tamanho do corpo dos monstros grandes (`Mundo.Corpos.cs`) e a cor/nome ainda estão em lugares diferentes (servidor e cliente).

## Ferramentas
`tools/captura.sh URL saida.png [largura,altura]` tira uma foto da página num Chrome real, com o jogo ao vivo.

## Ao acrescentar um comando ou campo, o terminal
- Campo novo no quadro: o terminal só o mostra se alguém acrescentar uma linha em `Interface.Desenho.cs` (o quadro chega inteiro, nada se perde).
- Célula ou monstro novo: aparece sozinho (os `js/dados/*.js` são embutidos).
- Comando novo: item em `Interface.Ordens.cs`, mandando `Enviar(new { cmd = "...", ... })`. Nunca copie a regra do jogo para lá: o servidor confere e responde pela crônica.
