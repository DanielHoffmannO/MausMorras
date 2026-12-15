using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

static partial class Quadro
{
    /// <summary>O peso da decisão pendente (ou null): aviso, gravidade e a dica de cada opção. Só descreve, não muda regra.</summary>
    [CampoDoQuadro("pesoDecisao")]
    private static object? PesoDaDecisaoPendente(Mundo mundo, int andar, bool completo)
    {
        if (mundo.DecisaoPendente is not { } d) return null;
        var p = d.Peso;
        object Opcao(OpcaoPeso o, bool prudente) => new
        {
            custo = PesoDaDecisao.Custo(o),
            ganho = o.Ganho,
            risco = o.Risco,
            riscoNome = PesoDaDecisao.NomeDoRisco(o.Risco),
            vidas = o.Vidas,
            prudente,
            padrao = prudente ? "Se você não responder, vale esta (a opção prudente)." : $"Se você não responder, vale «{d.Recusar}» (a opção prudente)."
        };
        return new { d.Id, aviso = p.Aviso, grav = p.Gravidade, sim = Opcao(p.Sim, false), nao = Opcao(p.Nao, true) };
    }
}
