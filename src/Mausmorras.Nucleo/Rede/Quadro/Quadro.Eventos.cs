using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

static partial class Quadro
{
    /// <summary>O evento do mundo em andamento (ou null): aparece no alto do mapa, no painel e no clima.</summary>
    [CampoDoQuadro("evento")]
    private static object? Evento(Mundo mundo, int andar, bool completo) =>
        mundo.EventoAtivo ? new { tipo = mundo.EventoTipo, nome = mundo.NomeDoEvento, restam = mundo.EventoRestam, onda = mundo.EventoOnda, ondas = mundo.OndasDoEvento } : null;
}
