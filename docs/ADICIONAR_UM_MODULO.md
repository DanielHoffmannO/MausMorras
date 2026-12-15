# Adicionar um assunto novo ao jogo

Um assunto (clima novo, bicho novo, construção nova...) é um conjunto de **arquivos novos**, um por camada. Nada de lista central: o jogo descobre cada peça sozinho. Os detalhes de cada passo (formato, faixas de números) estão em `ARQUITETURA.md`; aqui vai só a ordem.

Exemplo: o assunto `Neblina`.

1. **Simulação.** Crie `src/Mausmorras.Nucleo/Simulacao/<Pasta>/Mundo.Neblina.cs` (`<Pasta>` é o domínio: `Eventos/`, `Gente/`, `Economia/`, `Combate/`, `Sociedade/`...). É `public partial class Mundo` no namespace `Mausmorras.Nucleo.Simulacao`. A única ligação com o resto é uma chamada no ciclo (`Mundo/Mundo.cs`, `Avancar`) ou no dia (`Mundo/Mundo.Tempo.cs`).
2. **Save (se o assunto guarda estado).** No mesmo arquivo, um par `[ModuloSalvo("neblina")]` (gravar/carregar). Não mexa em `Mundo.Persistencia.cs`. Save antigo sem o módulo carrega com o valor padrão.
3. **Números novos (se tem espécie ou célula).** Valor explícito no fim de `Especie` (`Simulacao/Combate/Especie.cs`) ou de `TipoDeCelula` (`Mapa/TipoDeCelula.cs`), no bloco combinado. Nunca renumere.
4. **Campo do quadro (o que o cliente precisa ver).** `src/Mausmorras.Nucleo/Rede/Quadro/Quadro.Neblina.cs` com `[CampoDoQuadro("neblina")]`. Vira `estado.neblina` no navegador e fica no JSON que o terminal lê.
5. **Dados do cliente (símbolo, cor, nome).** Uma linha por célula ou monstro em `src/Mausmorras.Web/wwwroot/js/dados/NN-neblina.js`. O navegador e o terminal leem o mesmo arquivo.
6. **Desenho no navegador.** Se o campo do quadro precisa de desenho próprio, acrescente em `wwwroot/js/mapa/` (mapa e clima) ou `wwwroot/js/painel/` (painel e HUD) e, se for um arquivo novo, uma linha `<script>` no `index.html`. No terminal, uma linha em `Mausmorras.Aplicativo/Interface.Desenho.cs`.
7. **Comando do jogador (se houver).** Um `case` em `Rede/Relogio.cs` (`Executar`), o método em `Simulacao/Comandos/` e um item de menu em `wwwroot/js/menu/menu.js` e `Mausmorras.Aplicativo/Interface.Ordens.cs`.
8. **Legenda.** `src/Mausmorras.Web/wwwroot/legenda/NN-neblina.html` (um item por linha). Não mexa no `index.html`.
9. **Prova.** `src/Mausmorras.Testes/Simulacao/Teste.Neblina.cs` com `[Prova(ordem, "neblina")]` (ordem entre 300 e 8999). A prova `enums` já confere que todo número novo tem a sua linha em `js/dados/`.
10. **Conferir.** `docker build -f Dockerfile.web --target teste --build-arg CICLOS=300 .` (confira `/proc/loadavg`; use `flock /tmp/mm-teste.lock`). Um commit de uma linha: `neblina: descrição`.

Regra que não se quebra: o **formato do save, os números dos enums e o que a rede manda** não mudam para o que já existe; só se acrescenta.
