using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

static partial class Quadro
{
    /// <summary>O que falta para começar cada pesquisa ("" = nada): o painel mostra e trava o botão.</summary>
    [CampoDoQuadro("pesquisasfalta")]
    private static object? PesquisasFalta(Mundo mundo, int andar, bool completo) =>
        Mundo.Pesquisas.Select((_, i) => mundo.Pesquisado(i) ? "" : mundo.FaltaParaPesquisar(i) ?? "").ToArray();
}
