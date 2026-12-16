using Mausmorras.Nucleo.Geracao;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// A quarta masmorra: a Gruta Gelada (andares D1 a D3), com chão de gelo, neve e geleiras, morcegos, lobos e yetis,
/// e o Colosso de Gelo no fundo. Num save antigo, que não a tem, ela é aberta ao carregar.
/// </summary>
public sealed partial class Mundo
{
    public const int MasmorraDoGelo = 3;

    private static readonly MasmorraDeGigante Gruta = new(
        Id: MasmorraDoGelo, PrefixoDosAndares: "D", Andares: 3,
        Sitios: [(-100, -60), (-95, -120), (110, 75), (80, 120), (-60, 110), (150, -20), (-130, 20)],
        Gigante: Especie.Colosso, CiclosParaOutro: 3000,
        Visual: (mapa, _, _) => Congelar(mapa),
        BichoDaProfundidade: (m, profundidade) => profundidade switch
        {
            1 => m._random.Next(4) == 0 ? Especie.LoboGelado : Especie.Morcego,
            2 => m._random.Next(4) == 0 ? Especie.Yeti : Especie.LoboGelado,
            _ => m._random.Next(2) == 0 ? Especie.Yeti : Especie.LoboGelado
        },
        NoCaminho: a => a.NoCaminhoDoGelo, MarcarNoCaminho: a => a.NoCaminhoDoGelo = true, Escadas: a => a.Gelo, Alvo: Alvo.Gelo,
        Marchando: "marchando pra gruta gelada",
        Descoberta: "Uma gruta gelada foi encontrada nas matas: Masmorra D, com o Colosso de Gelo no fundo.",
        Renasceu: "!! Um novo Colosso de Gelo se ergue no fundo da gruta gelada.",
        NomeDoGigante: "Colosso de Gelo", PeriodoDaCaca: 3, RestoDaCaca: 2);

    /// <summary>Onde fica a boca da gruta gelada na vila (null se a gruta não existe).</summary>
    public Posicao? BocaDoGelo => Boca(Gruta);

    /// <summary>Dá pra chegar andando da praça até a boca da gruta gelada?</summary>
    public bool GeloAlcancavel() => Alcancavel(Gruta);

    /// <summary>Troca o visual da caverna: chão de gelo com manchas de neve, geleiras no lugar das paredes de rocha.</summary>
    private static void Congelar(MapaDaMasmorra mapa)
    {
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
            {
                switch (mapa[x, y])
                {
                    case TipoDeCelula.Chao:
                        mapa[x, y] = (x / 3 * 31 + y / 3 * 17) % 5 == 0 ? TipoDeCelula.Neve : TipoDeCelula.Gelo;
                        break;
                    case TipoDeCelula.Cogumelo:
                        mapa[x, y] = TipoDeCelula.Neve;
                        break;
                    case TipoDeCelula.Parede or TipoDeCelula.ParedeDecorada:
                        if (Quadrado(new Posicao(x, y), 1).Any(p => mapa.DentroDosLimites(p.X, p.Y) && mapa[p.X, p.Y] is not (TipoDeCelula.Parede or TipoDeCelula.ParedeDecorada or TipoDeCelula.Geleira)))
                            mapa[x, y] = TipoDeCelula.Geleira;
                        break;
                }
            }
    }
}
