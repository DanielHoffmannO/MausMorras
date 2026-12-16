using Mausmorras.Nucleo.Geracao;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

public sealed partial class Mundo
{
    private const int LarguraDasCavernas = 240, AlturaDasCavernas = 160;
    /// <summary>Tamanho do mundo novo; o save antigo (600x400) continua com o tamanho que tinha.</summary>
    internal const int LarguraPadrao = 1000, AlturaPadrao = 700, LarguraAntiga = 600, AlturaAntiga = 400;

    private int LarguraDaVila = LarguraPadrao, AlturaDaVila = AlturaPadrao;

    /// <summary>Quantas vezes a superfície é maior que a antiga (240 mil células): o que era contado pro mapa velho cresce junto.</summary>
    private double Escala => LarguraDaVila * AlturaDaVila / (double)(LarguraAntiga * AlturaAntiga);
    /// <summary>Terreno (serras, lagos, ruínas) cresce com a área; bicho cresce menos, pra não pesar nem lotar a mata.</summary>
    private int PorArea(int antigo) => (int)Math.Round(antigo * Escala);
    private int PorBicho(int antigo) => (int)Math.Round(antigo * Math.Min(Escala, 2.0));

    /// <summary>Quantos andares tem cada masmorra; a primeira é a mais funda e guarda o dragão.</summary>
    private static readonly int[] AndaresPorMasmorra = { 5, 4, 3 };
    private static readonly string[] LetrasDasMasmorras = { "A", "B", "C" };

    private int _andarDoDragao;

    private static int LotacaoDe(int profundidade) => 50 + profundidade * 12;

    private void GerarMundo()
    {
        var entradas = new List<Posicao>();
        Andares.Add(GerarVila(entradas));
        Monstros.Add(new List<Monstro>());
        _pisadas = new int[LarguraDaVila * AlturaDaVila];

        for (var m = 0; m < AndaresPorMasmorra.Length; m++)
            GerarMasmorra(m, entradas[m]);

        foreach (var _ in Andares) _temAcampamento.Add(false);
        _andarDoDragao = Andares.Last(a => a.Masmorra == 0).Indice;
        MarcarCaminhoDoCovil();
        AtualizarDescidas();
        DesenharPaisagem();
        PovoarMonstros();
        foreach (var g in MasmorrasDeGigante) PrepararMasmorraDeGigante(g, povoar: true);
    }

    // --- superfície ---------------------------------------------------------------------------

    private Andar GerarVila(List<Posicao> entradas)
    {
        var (mapa, salas, _) = new GeradorDeVila(densidadeDeArvores: 0.08).Gerar(LarguraDaVila, AlturaDaVila, _random);
        var praca = new Posicao(salas[0].X, salas[0].Y);

        // praça maior que a do jogo original: precisa caber a população inteira
        Limpar(mapa, praca, 9, 7);
        mapa[praca.X, praca.Y] = TipoDeCelula.Fogueira;

        entradas.Add(new Posicao(praca.X, praca.Y + 10));
        entradas.Add(new Posicao(praca.X + 135, praca.Y - 78));
        entradas.Add(new Posicao(praca.X - 150, praca.Y + 85));

        Manchas(mapa, PorArea(38), 5, 14, 3, 10, TipoDeCelula.Pedra, praca, entradas); // serras
        Manchas(mapa, PorArea(32), 3, 10, 2, 6, TipoDeCelula.Agua, praca, entradas); // lagos
        foreach (var e in entradas)
        {
            Limpar(mapa, e, 3, 3);
            mapa[e.X, e.Y] = TipoDeCelula.EntradaMasmorra;
            Conectar(mapa, e, new Posicao(praca.X, praca.Y + 2));
        }

        for (var x = 0; x < LarguraDaVila; x++)
            for (var y = 0; y < AlturaDaVila; y++)
                mapa.MarcarExplorada(x, y);
        return new Andar(0, "Vila", 0, -1, mapa, new Posicao(praca.X, praca.Y + 2));
    }

    private static void Limpar(MapaDaMasmorra mapa, Posicao centro, int raioX, int raioY)
    {
        for (var x = centro.X - raioX; x <= centro.X + raioX; x++)
            for (var y = centro.Y - raioY; y <= centro.Y + raioY; y++)
                if (mapa.DentroDosLimites(x, y)) mapa[x, y] = TipoDeCelula.Chao;
    }

    /// <summary>Manchas ovais (serras, lagos) com espaço entre elas; nunca perto da praça nem das entradas.</summary>
    private void Manchas(MapaDaMasmorra mapa, int quantas, int minX, int maxX, int minY, int maxY, TipoDeCelula tipo, Posicao praca, List<Posicao> entradas)
    {
        for (var i = 0; i < quantas; i++)
        {
            for (var tentativa = 0; tentativa < 50; tentativa++)
            {
                var centro = new Posicao(_random.Next(14, mapa.Largura - 14), _random.Next(12, mapa.Altura - 12));
                if (Distancia(centro, praca) < 38 || entradas.Any(e => Distancia(centro, e) < 22)) continue;

                int rx = _random.Next(minX, maxX), ry = _random.Next(minY, maxY);
                for (var x = -rx; x <= rx; x++)
                    for (var y = -ry; y <= ry; y++)
                        if (x * x * ry * ry + y * y * rx * rx <= rx * rx * ry * ry)
                            mapa[centro.X + x, centro.Y + y] = tipo;
                break;
            }
        }
    }

    /// <summary>Se algo ficou isolado da praça, abre um caminho em L até lá.</summary>
    private static void Conectar(MapaDaMasmorra mapa, Posicao de, Posicao para)
    {
        if (CalcularAlcancaveis(mapa, para).Contains(de)) return;
        var p = de;
        while (p != para)
        {
            p = p.X != para.X ? new Posicao(p.X + Math.Sign(para.X - p.X), p.Y) : new Posicao(p.X, p.Y + Math.Sign(para.Y - p.Y));
            if (!mapa.EhCaminhavel(p)) mapa[p.X, p.Y] = TipoDeCelula.Grama;
        }
    }

    private static HashSet<Posicao> CalcularAlcancaveis(MapaDaMasmorra mapa, Posicao origem)
    {
        var visto = new HashSet<Posicao> { origem };
        var fila = new Queue<Posicao>();
        fila.Enqueue(origem);
        while (fila.TryDequeue(out var p))
            foreach (var n in Lados.Select(lado => p + lado))
                if (mapa.EhCaminhavel(n) && visto.Add(n)) fila.Enqueue(n);
        return visto;
    }

    /// <summary>As pedras (fora da borda do mapa) que encostam num lugar que se alcança andando, em ordem de coluna e linha.</summary>
    private static IEnumerable<Posicao> PedrasAoAlcance(MapaDaMasmorra mapa, HashSet<Posicao> alcancaveis)
    {
        for (var x = 1; x < mapa.Largura - 1; x++)
            for (var y = 1; y < mapa.Altura - 1; y++)
                if (mapa[x, y] == TipoDeCelula.Pedra && Lados.Any(l => alcancaveis.Contains(new Posicao(x + l.X, y + l.Y))))
                    yield return new Posicao(x, y);
    }

    // --- masmorras ----------------------------------------------------------------------------

    /// <summary>Um andar de caverna: o gerador marca uma escada por andar; no último não há pra onde descer (vira chão). A chegada leva a saída pra vila.</summary>
    private (MapaDaMasmorra Mapa, Posicao Chegada, Posicao? Escada) GerarCaverna(int profundidade, bool ultimo)
    {
        var (mapa, salas, _) = new GeradorDeMasmorra(maxSalas: 140, larguraCorredor: 2).Gerar(LarguraDasCavernas, AlturaDasCavernas, profundidade, _random);
        var chegada = salas[0].Centro;
        mapa[chegada.X, chegada.Y] = TipoDeCelula.SaidaParaVila;

        Posicao? escada = null;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa[x, y] == TipoDeCelula.Escada)
                {
                    if (ultimo) mapa[x, y] = TipoDeCelula.Chao;
                    else escada = new Posicao(x, y);
                }
        return (mapa, chegada, escada);
    }

    private void GerarMasmorra(int masmorra, Posicao entrada)
    {
        var pai = Andares[0];
        var noPai = entrada;
        var total = AndaresPorMasmorra[masmorra];

        for (var d = 1; d <= total; d++)
        {
            var (mapa, chegada, escada) = GerarCaverna(d, ultimo: d == total);
            Povoar(mapa, d, chegada);
            var andar = new Andar(Andares.Count, $"{LetrasDasMasmorras[masmorra]}{d}", d, masmorra, mapa, chegada) { Pai = pai.Indice, NoPai = noPai };
            Andares.Add(andar);
            Monstros.Add(new List<Monstro>());
            pai.Descidas[noPai] = andar.Indice;

            pai = andar;
            if (escada is { } e) noPai = e;
        }
    }

    /// <summary>Marca as escadas que levam da vila ao covil do dragão.</summary>
    private void MarcarCaminhoDoCovil()
    {
        for (var a = Andares[_andarDoDragao]; a.Pai is { } paiIndice; a = Andares[paiIndice])
        {
            var pai = Andares[paiIndice];
            pai.NoCaminhoDoCovil = true;
            pai.Covil.Add(a.NoPai);
        }
        Andares[_andarDoDragao].NoCaminhoDoCovil = true;
    }

    /// <summary>Os exploradores só se interessam pelas escadas das masmorras que ainda têm o que descobrir.</summary>
    private void AtualizarDescidas()
    {
        var abertas = Andares[0].Descidas
            .Where(d => Andares.Any(a => a.Masmorra == Andares[d.Value].Masmorra && !a.Explorado))
            .Select(d => d.Key);
        Andares[0].AtivarDescidas(abertas);
    }

    /// <summary>Espalha o que torna uma caverna interessante: cogumelos, cristais, baús, armadilhas...</summary>
    private void Povoar(MapaDaMasmorra mapa, int profundidade, Posicao chegada)
    {
        void Espalhar(TipoDeCelula tipo, int grupos, int porGrupo)
        {
            for (var g = 0; g < grupos; g++)
            {
                if (SortearChao(mapa, chegada, 12) is not { } c) continue;
                mapa[c.X, c.Y] = tipo;
                for (var i = 1; i < porGrupo; i++)
                {
                    int x = c.X + _random.Next(-2, 3), y = c.Y + _random.Next(-2, 3);
                    if (mapa[x, y] == TipoDeCelula.Chao) mapa[x, y] = tipo;
                }
            }
        }

        Espalhar(TipoDeCelula.Cogumelo, 30, 5);
        Espalhar(TipoDeCelula.Cristal, 6 + profundidade * 5, 3);
        Espalhar(TipoDeCelula.Armadilha, 12 + profundidade * 9, 2);
        Espalhar(TipoDeCelula.Bau, 8 + profundidade * 2, 1);
        Espalhar(TipoDeCelula.Ossos, 14, 3);
        Espalhar(TipoDeCelula.Tocha, 25, 1);
        Espalhar(TipoDeCelula.Altar, 2, 1);
    }

    private Posicao? SortearChao(MapaDaMasmorra mapa, Posicao longeDe, int minimo)
    {
        for (var t = 0; t < 200; t++)
        {
            var p = new Posicao(_random.Next(mapa.Largura), _random.Next(mapa.Altura));
            if (mapa[p.X, p.Y] == TipoDeCelula.Chao && Distancia(p, longeDe) >= minimo) return p;
        }
        return null;
    }

    // --- monstros -----------------------------------------------------------------------------

    private void PovoarMonstros()
    {
        for (var n = 1; n < Andares.Count; n++)
            for (var i = 0; i < LotacaoDe(Andares[n].Profundidade); i++) NascerMonstro(n);
        NascerMonstro(_andarDoDragao, Especie.Dragao);

        RepovoarSelvagens(tudoDeUmaVez: true);
        RepovoarBiomas(tudoDeUmaVez: true);
    }

    private void NascerMonstro(int andarIndice, Especie? especie = null)
    {
        var andar = Andares[andarIndice];
        // nas cavernas fundas, de vez em quando nasce um mago sombrio (no máximo um por andar)
        if (especie is null && andar.Profundidade >= 2 && _random.Next(10) == 0 && !Monstros[andarIndice].Any(m => m.Especie == Especie.Mago))
            especie = Especie.Mago;
        especie ??= MasmorraDeGiganteDe(andar) is { } gigante ? gigante.BichoDaProfundidade(this, andar.Profundidade) : andar.Profundidade switch
        {
            1 => _random.Next(3) == 0 ? Especie.Goblin : Especie.Rato,
            2 => _random.Next(4) == 0 ? Especie.Orc : Especie.Goblin,
            3 => _random.Next(4) == 0 ? Especie.Troll : Especie.Orc,
            _ => _random.Next(2) == 0 ? Especie.Troll : Especie.Orc
        };
        for (var tentativa = 0; tentativa < 200; tentativa++)
        {
            var p = new Posicao(_random.Next(andar.Mapa.Largura), _random.Next(andar.Mapa.Altura));
            if (!andar.Mapa.EhCaminhavel(p) || Distancia(p, andar.Chegada) < 22) continue;
            Monstros[andarIndice].Add(especie == Especie.Mago ? CriarMago(p, false) : Monstro.Criar(especie.Value, p, Ameaca));
            return;
        }
    }

    /// <summary>Quantos bichos repor agora: todos os que faltam na carga inicial; depois, um de cada vez, pra mata se recompor devagar.</summary>
    private static int QuantosRepor(int faltam, bool tudoDeUmaVez) => tudoDeUmaVez ? faltam : Math.Min(1, faltam);

    /// <summary>A mata fora da vila tem lobos, ogros, gigantes e wyverns, sempre longe da praça.</summary>
    private void RepovoarSelvagens(bool tudoDeUmaVez = false)
    {
        var vila = Andares[0];
        (Especie Especie, int Quantos, int Longe)[] bando =
        {
            (Especie.Lobo, PorBicho(40), 60), (Especie.Ogro, PorBicho(14), 85), (Especie.Gigante, Escala > 1.5 ? 4 : 3, 130), (Especie.Wyvern, Escala > 1.5 ? 3 : 2, 160)
        };

        foreach (var (especie, quantos, longe) in bando)
        {
            var faltam = quantos - Monstros[0].Count(m => m.Especie == especie);
            if (especie == Especie.Lobo) { RepovoarLobos(faltam, longe, tudoDeUmaVez); continue; }
            // na carga inicial nasce tudo; depois, um de cada vez, pra a mata se recompor devagar
            for (var i = 0; i < QuantosRepor(faltam, tudoDeUmaVez); i++)
            {
                for (var tentativa = 0; tentativa < 100; tentativa++)
                {
                    var p = new Posicao(_random.Next(2, vila.Mapa.Largura - 2), _random.Next(2, vila.Mapa.Altura - 2));
                    if (!vila.Mapa.EhCaminhavel(p) || Distancia(p, vila.Chegada) < longe || PertoDeCidade(p)) continue;
                    var novo = Monstro.Criar(especie, p, Ameaca);
                    Encorpar(novo, 0);
                    Monstros[0].Add(novo);
                    break;
                }
            }
        }
    }
}
