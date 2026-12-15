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
    private const int AndaresDaLava = 3, CiclosParaOutroTita = 3300;

    private bool _lavaNova;

    /// <summary>Onde fica a boca do vulcão na vila (null se ele não existe).</summary>
    public Posicao? BocaDaLava => Andares.FirstOrDefault(a => a.Masmorra == MasmorraDaLava && a.Profundidade == 1) is { } d ? d.NoPai : null;

    /// <summary>Dá pra chegar andando da praça até a boca do vulcão?</summary>
    public bool LavaAlcancavel() =>
        BocaDaLava is { } boca && CalcularAlcancaveis(Andares[0].Mapa, Andares[0].Chegada).Contains(boca);

    private Especie EspecieDaLava(int profundidade) => profundidade switch
    {
        1 => _random.Next(4) == 0 ? Especie.Salamandra : Especie.Diabrete,
        2 => _random.Next(4) == 0 ? Especie.Golem : Especie.Salamandra,
        _ => _random.Next(2) == 0 ? Especie.Golem : Especie.Salamandra
    };

    /// <summary>Cria o vulcão se ainda não existe e (re)marca por onde as expedições chegam até ele.</summary>
    private void PrepararLava(bool povoar)
    {
        if (!Andares.Any(a => a.Masmorra == MasmorraDaLava)) GerarLava(povoar);
        MarcarCaminhoDaLava();
    }

    private void GerarLava(bool povoar)
    {
        var vila = Andares[0];
        if (EscolherBocaDaLava(vila) is not { } entrada) return; // sem lugar na vila: o jogo segue sem o vulcão

        foreach (var p in Quadrado(entrada, 3))
            if (vila.Mapa.DentroDosLimites(p.X, p.Y)) vila.Mapa[p.X, p.Y] = TipoDeCelula.Chao;
        vila.Mapa[entrada.X, entrada.Y] = TipoDeCelula.EntradaMasmorra;
        AbrirEstrada(vila, entrada);
        vila.Reconstruir();

        var pai = vila;
        var noPai = entrada;
        for (var d = 1; d <= AndaresDaLava; d++)
        {
            var (mapa, salas, _) = new GeradorDeMasmorra(maxSalas: 140, larguraCorredor: 2).Gerar(LarguraDasCavernas, AlturaDasCavernas, d, _random);
            var chegada = salas[0].Centro;
            mapa[chegada.X, chegada.Y] = TipoDeCelula.SaidaParaVila;

            Posicao? escada = null;
            for (var x = 0; x < mapa.Largura; x++)
                for (var y = 0; y < mapa.Altura; y++)
                    if (mapa[x, y] == TipoDeCelula.Escada)
                    {
                        if (d == AndaresDaLava) mapa[x, y] = TipoDeCelula.Chao;
                        else escada = new Posicao(x, y);
                    }

            Povoar(mapa, d, chegada);
            Derreter(mapa, chegada, escada);

            var andar = new Andar(Andares.Count, $"E{d}", d, MasmorraDaLava, mapa, chegada) { Pai = pai.Indice, NoPai = noPai };
            Andares.Add(andar);
            Monstros.Add(new List<Monstro>());
            _temAcampamento.Add(false);
            pai.Descidas[noPai] = andar.Indice;

            pai = andar;
            if (escada is { } e) noPai = e;
        }

        var fundo = Andares.Count - 1;
        Monstros[fundo].Add(NovoTita(fundo));
        if (povoar)
            for (var n = fundo - AndaresDaLava + 1; n <= fundo; n++)
                for (var i = 0; i < LotacaoDe(Andares[n].Profundidade); i++) NascerMonstro(n);
        _lavaNova = true;
        AtualizarDescidas();
    }

    private Monstro NovoTita(int andarIndice)
    {
        var andar = Andares[andarIndice];
        for (var t = 0; t < 300; t++)
        {
            var p = new Posicao(_random.Next(andar.Mapa.Largura), _random.Next(andar.Mapa.Altura));
            if (andar.Mapa.EhCaminhavel(p) && Distancia(p, andar.Chegada) >= 40) return Monstro.Criar(Especie.Tita, p, Ameaca);
        }
        return Monstro.Criar(Especie.Tita, andar.Chegada + new Posicao(1, 0), Ameaca);
    }

    /// <summary>Um lugar da mata, longe da praça, das outras bocas e das cidades, onde dá pra abrir o vulcão sem derrubar nada.</summary>
    private Posicao? EscolherBocaDaLava(Andar vila)
    {
        var praca = vila.Chegada;
        (int X, int Y)[] sitios = { (70, -110), (125, -75), (-45, -135), (135, 45), (-125, -95), (45, 145), (-140, -35), (160, 90) };
        foreach (var (dx, dy) in sitios)
        {
            var p = new Posicao(praca.X + dx, praca.Y + dy);
            if (p.X < 8 || p.Y < 8 || p.X >= LarguraDaVila - 8 || p.Y >= AlturaDaVila - 8) continue;
            if (PertoDeCidade(p) || vila.Descidas.Keys.Any(e => Distancia(e, p) < 25)) continue;
            if (Quadrado(p, 3).Any(q => !Livre(vila.Mapa[q.X, q.Y]))) continue;
            if (Rota(p, praca).Count == 0) continue;
            return p;
        }
        return null;
    }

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

    /// <summary>Marca, do alto até o vulcão, as escadas que uma expedição contra o Titã precisa pegar.</summary>
    private void MarcarCaminhoDaLava()
    {
        var fundo = Andares.LastOrDefault(a => a.Masmorra == MasmorraDaLava);
        if (fundo is null) return;
        for (var a = fundo; a.Pai is { } paiIndice; a = Andares[paiIndice])
        {
            var pai = Andares[paiIndice];
            pai.NoCaminhoDaLava = true;
            pai.Lava.Add(a.NoPai);
        }
    }

    private void MarcharParaALava(Habitante h, Andar andar)
    {
        if (!andar.NoCaminhoDaLava) { h.Acao = "marchando pro chefe"; Subir(h, andar); return; }
        h.Acao = "marchando pro vulcão";
        if (andar.Lava.Contains(h.Posicao)) DescerPelaCorda(h, andar.Descidas[h.Posicao]);
        else if (!Caminhar(h, andar, Alvo.Lava)) h.Expedicao = false;
    }

    /// <summary>De tempos em tempos um novo Titã se forma no fundo do vulcão, se o anterior caiu.</summary>
    private void AvancarLava()
    {
        var fundo = Andares.LastOrDefault(a => a.Masmorra == MasmorraDaLava);
        if (fundo is null) return;
        if (_lavaNova)
        {
            _lavaNova = false;
            Anotar("Um vulcão foi encontrado nas matas: Masmorra E, com o Titã de Magma no fundo.", Em(0, BocaDaLava ?? Andares[0].Chegada));
        }
        if (Ciclo % CiclosParaOutroTita != 0 || Monstros[fundo.Indice].Any(m => m.Especie == Especie.Tita)) return;
        Monstros[fundo.Indice].Add(NovoTita(fundo.Indice));
        Anotar("!! Um novo Titã de Magma se ergue no fundo do vulcão.", Em(fundo.Indice, fundo.Chegada));
    }
}
