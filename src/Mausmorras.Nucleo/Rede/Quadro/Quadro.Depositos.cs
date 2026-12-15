using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

static partial class Quadro
{
    /// <summary>Minas abertas e jazidas já achadas (as ocultas nunca vão pra tela): o cliente escurece a mina conforme ela esvazia.</summary>
    [CampoDoQuadro("depositos")]
    private static object? Depositos(Mundo mundo, int andar, bool completo) => andar != 0 ? null :
        mundo.Depositos.Where(d => d.Estado != EstadoDeDeposito.Oculto)
            .Select(d => new { d.Id, d.X, d.Y, estado = (int)d.Estado, restam = d.Restante, inicial = d.Inicial, nome = "mina " + mundo.NomeDoDeposito(d) }).ToArray();
}
