using Mausmorras.Nucleo.Simulacao;

namespace Mausmorras.Nucleo.Rede;

static partial class Quadro
{
    /// <summary>Uma masmorra por letra, com o nome que a pessoa lê ("Caverna A", "Gruta gelada D", "Vulcão E"): vai nas abas de andar e na legenda.</summary>
    [CampoDoQuadro("masmorras")]
    private static object? Masmorras(Mundo mundo, int andar, bool completo) =>
        mundo.Andares.Where(a => a.Masmorra >= 0 && a.Profundidade == 1)
            .Select(a => new { letra = a.Nome[..1], nome = (a.Masmorra == Mundo.MasmorraDoGelo ? "Gruta gelada " : a.Masmorra == Mundo.MasmorraDaLava ? "Vulcão " : "Caverna ") + a.Nome[..1] }).ToArray();

    /// <summary>Dados soltos pro HUD de cima: se a biblioteca já existe (pro objetivo) e onde está um invasor (pro selo levar a câmera até ele).</summary>
    [CampoDoQuadro("hud")]
    private static object? Hud(Mundo mundo, int andar, bool completo)
    {
        var invasor = mundo.Monstros[0].FirstOrDefault(m => m.Invasor);
        return new { biblioteca = mundo.TemBiblioteca, invasor = invasor is null ? null : new[] { invasor.Posicao.X, invasor.Posicao.Y } };
    }
}
