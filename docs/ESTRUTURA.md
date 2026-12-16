# Estrutura do repositório

Um jogo, dois clientes: o navegador (`Mausmorras.Web`) e o terminal (`Mausmorras.Aplicativo`) mostram o MESMO mundo, da mesma simulação (`Mausmorras.Nucleo`). Regras e passo a passo: `ARQUITETURA.md` e `ADICIONAR_UM_MODULO.md`.

```
Mausmorras.slnx             a solução (4 projetos)
Dockerfile.web              imagem do jogo no navegador; alvo "teste" roda as provas (fica na raiz: o build de produção usa este caminho)
Dockerfile                  imagem do terminal (ttyd)
.editorconfig               estilo: UTF-8, LF, 4 espaços em C# (2 em html/css/js/csproj)
README.md                   visão, como rodar (web e terminal) e como testar
docs/                       ARQUITETURA, ADICIONAR_UM_MODULO, ESTRUTURA (este), PLANO_MUNDO_GRANDE, IDEIAS
tools/                      captura.sh (foto da página num Chrome descartável) e captura.js

src/
  Directory.Build.props     net10.0, nullable, usings implícitos e TreatWarningsAsErrors para todos

  Mausmorras.Nucleo/        O NÚCLEO ÚNICO (sem ASP.NET, sem terminal)
    Mapa/                   MapaDaMasmorra, TipoDeCelula (enum das células, números fixos), Posicao
    Geracao/                geradores de terreno (masmorra, vila), conectividade, sorteio ponderado
    Itens/                  catálogo de equipamentos (os geradores ainda sorteiam itens: mexer mudaria as sementes)
    Simulacao/              a classe parcial Mundo, namespace Mausmorras.Nucleo.Simulacao
      Mundo/                ciclo (Mundo.cs), tempo, save (Persistencia, SalvarSemTravar, Extras), geração, paisagem, biomas, faxina, Andar, enums Alvo e Estacao
      Gente/                habitantes, movimento, ofícios (enum Oficio), família, idade, letras, moral, heróis, capitã
      Economia/             tesouro, trabalho, obras, depósitos e veios de minério, pesquisas, barcos
      Combate/              luta, combate, Monstro, enum Especie, chefes, corpos grandes, magos, bandos, caça, pântano
      Eventos/              eventos, desastres, festas, clima, fogo, masmorras de gigante (MasmorrasDeGigante: o que gelo e lava têm de igual; Gelo e Lava só dizem o que muda), corrupção
      Sociedade/            cidades, guerras, decisões (+ pesos), decretos, interações, sociedade
      Comandos/             o que o jogador manda: comandos e ações do menu
      Registro/             crônica e história
    Rede/                   o que vai e vem entre o jogo e os clientes
      Quadro.cs             o JSON que a rede carrega (campos de módulos descobertos em Quadro/)
      Quadro/               um arquivo por campo de módulo (Quadro.Assunto.cs)
      Relogio.cs            dá corda no mundo, grava o save, executa os comandos
      Visao.cs, Mapas.cs    o que cada cliente de rede vê (mapa inteiro ou só as mudanças)

  Mausmorras.Web/           CLIENTE 1: só o host
    Program.cs              monta o servidor (poucas linhas)
    Hospedagem/             liga o Relogio ao ciclo de vida do servidor
    Rotas/                  /ws (JogoWebSocket) e /dados-modulos.js + /legenda.html (ModulosDoCliente)
    wwwroot/
      index.html            só a marcação; carrega os scripts em ordem
      css/                  estilo.css, hud.css
      js/nucleo/            dados (listas por posição), estado, rede (WebSocket), principal
      js/mapa/              desenho do mapa e do minimapa, clima
      js/painel/            painel lateral e HUD
      js/entrada/           teclado, mouse e toque
      js/menu/              menu de contexto (botão direito)
      js/dados/             uma célula ou monstro por linha, um arquivo por módulo (viram /dados-modulos.js)
      legenda/              um trecho da legenda por assunto (viram /legenda.html)

  Mausmorras.Aplicativo/    CLIENTE 2: o terminal
    Programa.cs             entrada (--servidor, --teste)
    Fonte.cs                de onde vem o quadro: em processo ou por WebSocket
    Interface*.cs           teclas, menu de ordens, desenho
    Tela.cs, Dados.cs, Json.cs   grade de texto em memória, dados do navegador embutidos, JSON
    Provas.cs               provas do cliente (--teste)

  Mausmorras.Testes/        as provas (console, [Prova] descoberta por reflexão); fora da imagem do jogo
    Programa.cs, Teste.cs, Prova.cs, Ajudas.cs   entrada, executor, atributo, atalhos das provas (avançar N ciclos, save em JSON, gzip, contar bioma, posições do mapa)
    Simulacao/              uma prova por assunto do jogo
    Persistencia/           save, formato antigo (referencia/ embutida), save sem travar
    Rede/                   quadro, mapa na rede, HUD
    Estrutura/              enums, medidas, mundo maior
```
