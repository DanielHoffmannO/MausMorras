using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

static partial class Quadro
{
    /// <summary>Humor da vila (barra no topo e no painel) e o de cada morador (ficha): ver Mundo.Moral.cs.</summary>
    [CampoDoQuadro("moral")]
    private static object? Moral(Mundo mundo, int andar, bool completo) => mundo.QuadroDoHumor(completo);
}
