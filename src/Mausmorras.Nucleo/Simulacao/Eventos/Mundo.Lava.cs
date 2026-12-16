using Mausmorras.Nucleo.Geracao;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// A quinta masmorra: o Vulcão (andares E1 a E3), com chão de cinzas, rocha de basalto e poças de lava que queimam
/// quem pisa, diabretes, salamandras e golens, e o Titã de Magma no fundo. Num save antigo, que não o tem, ele é aberto ao carregar.
/// </summary>
public sealed partial class Mundo
{
    public const int MasmorraDaLava = 4;

    private static readonly MasmorraDeGigante Vulcao = new(
        Id: MasmorraDaLava, PrefixoDosAndares: "E", Andares: 3,
        Sitios: [(70, -110), (125, -75), (-45, -135), (135, 45), (-125, -95), (45, 145), (-140, -35), (160, 90)],
        Gigante: Especie.Tita, CiclosParaOutro: 3300,
        Visual: Derreter,
        BichoDaProfundidade: (m, profundidade) => profundidade switch
        {
            1 => m._random.Next(4) == 0 ? Especie.Salamandra : Especie.Diabrete,
            2 => m._random.Next(4) == 0 ? Especie.Golem : Especie.Salamandra,
            _ => m._random.Next(2) == 0 ? Especie.Golem : Especie.Salamandra
        },
        NoCaminho: a => a.NoCaminhoDaLava, MarcarNoCaminho: a => a.NoCaminhoDaLava = true, Escadas: a => a.Lava, Alvo: Alvo.Lava,
        Marchando: "marchando pro vulcão",
        Descoberta: "Um vulcão foi encontrado nas matas: Masmorra E, com o Titã de Magma no fundo.",
        Renasceu: "!! Um novo Titã de Magma se ergue no fundo do vulcão.",
        NomeDoGigante: "Titã de Magma", PeriodoDaCaca: 5, RestoDaCaca: 4);

    /// <summary>Onde fica a boca do vulcão na vila (null se ele não existe).</summary>
    public Posicao? BocaDaLava => Boca(Vulcao);

    /// <summary>Dá pra chegar andando da praça até a boca do vulcão?</summary>
    public bool LavaAlcancavel() => Alcancavel(Vulcao);

    /// <summary>Troca o visual da caverna: cinzas no chão, poças de lava nos salões, basalto no lugar das paredes de rocha.</summary>
    private static void Derreter(MapaDaMasmorra mapa, Posicao chegada, Posicao? escada)
    {
        static bool Rocha(TipoDeCelula c) => c is TipoDeCelula.Parede or TipoDeCelula.ParedeDecorada or TipoDeCelula.Basalto;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
            {
                var aqui = new Posicao(x, y);
                switch (mapa[x, y])
                {
                    case TipoDeCelula.Chao:
                        // poças redondas num bloco de 6x6 a cada tanto, só no meio dos salões e longe de onde se chega e se desce
                        var poca = (x / 6 * 29 + y / 6 * 43) % 11 == 0 && Math.Abs(x % 6 - 2.5) + Math.Abs(y % 6 - 2.5) <= 3
                            && Distancia(aqui, chegada) > 6 && (escada is not { } e || Distancia(aqui, e) > 6)
                            && Quadrado(aqui, 1).All(p => !Rocha(mapa[p.X, p.Y]) && mapa[p.X, p.Y] is not (TipoDeCelula.SaidaParaVila or TipoDeCelula.Escada));
                        mapa[x, y] = poca ? TipoDeCelula.Lava : TipoDeCelula.Cinzas;
                        break;
                    case TipoDeCelula.Cogumelo:
                        mapa[x, y] = TipoDeCelula.Cinzas;
                        break;
                    case TipoDeCelula.Parede or TipoDeCelula.ParedeDecorada:
                        if (Quadrado(aqui, 1).Any(p => mapa.DentroDosLimites(p.X, p.Y) && !Rocha(mapa[p.X, p.Y])))
                            mapa[x, y] = TipoDeCelula.Basalto;
                        break;
                }
            }
    }

    /// <summary>Quem pisa na lava se queima. A lava não some: o dano por passo é pequeno (quem cruza uma poça sente, quem se demora morre).</summary>
    internal void QueimarNaLava(Habitante h)
    {
        h.Vida -= _random.Next(1, 3 + Andares[h.Andar].Profundidade);
        h.Ferimento = "na lava";
    }
}
