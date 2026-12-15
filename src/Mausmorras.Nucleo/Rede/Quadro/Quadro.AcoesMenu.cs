using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

static partial class Quadro
{
    /// <summary>Pontos de guarda do menu (guerreira posta no lugar): [x, y, quantas guardam]. O cliente desenha uma bandeirinha.</summary>
    [CampoDoQuadro("postos")]
    private static object? PostosDoMenu(Mundo mundo, int andar, bool completo) =>
        mundo.Chamados.Where(c => c.Tipo == Mundo.Chamado.Guarda && c.Andar == andar)
            .GroupBy(c => (c.X, c.Y)).Select(g => new[] { g.Key.X, g.Key.Y, g.Count() }).ToArray();
}
