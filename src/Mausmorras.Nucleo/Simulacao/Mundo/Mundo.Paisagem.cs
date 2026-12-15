using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Geografia que dá cara ao mapa: rio, pontes, estradas, praias, campos de flores, ruínas e lagos.</summary>
public sealed partial class Mundo
{
    private const int LagosPorCaverna = 6;
    private int MinasNasSerras => PorArea(16);
    private int RuinasNaMata => PorArea(18);
    private int CirculosDePedra => PorArea(7);
    private int CamposDeFlores => PorArea(120);

    /// <summary>
    /// Vale pro mundo novo e pro save de antes da paisagem: se a vila ainda não tem estrada, desenha tudo,
    /// só em terreno livre, sem encostar no que a população construiu.
    /// </summary>
    private void DesenharPaisagem()
    {
        var vila = Andares[0];
        if (Contar(vila.Mapa, TipoDeCelula.Estrada) > 0) { AbrirMinas(vila); AbrirPantanos(vila); return; }

        CavarRio(vila);
        foreach (var entrada in vila.Descidas.Keys.OrderBy(e => Distancia(e, vila.Chegada))) AbrirEstrada(vila, entrada);
        FundarVizinhas();
        FazerPraias(vila.Mapa);
        for (var i = 0; i < RuinasNaMata; i++) ErguerRuina();
        for (var i = 0; i < CirculosDePedra; i++) ErguerCirculo();
        for (var i = 0; i < CamposDeFlores; i++) Semeadura(vila);
        foreach (var caverna in Andares.Skip(1)) AlagarCaverna(caverna);
        AbrirMinas(vila);
        AbrirPantanos(vila);
        AbrirBiomas(vila);
        AjustarTodosOsVeios();
        vila.Reconstruir();
    }

    /// <summary>
    /// Nas bordas das serras, onde dá pra chegar andando, abrem-se minas. Vale pro mundo novo e pro save antigo
    /// (só abre se ainda não houver nenhuma).
    /// </summary>
    private void AbrirMinas(Andar vila)
    {
        _minas = Contar(vila.Mapa, TipoDeCelula.Mina);
        if (_minas > 0 || _depositosIniciados) { ReconciliarDepositos(vila); return; } // com depósitos salvos, mina esgotada não reabre sozinha

        var mapa = vila.Mapa;
        var alcancaveis = CalcularAlcancaveis(mapa, vila.Chegada);
        var candidatas = new List<Posicao>();
        for (var x = 1; x < mapa.Largura - 1; x++)
            for (var y = 1; y < mapa.Altura - 1; y++)
                if (mapa[x, y] == TipoDeCelula.Pedra && Lados.Any(l => alcancaveis.Contains(new Posicao(x + l.X, y + l.Y)))
                    && !PertoDeCidade(new Posicao(x, y)) && Distancia(new Posicao(x, y), vila.Chegada) > 25)
                    candidatas.Add(new Posicao(x, y));

        var abertas = new List<Posicao>();
        for (var t = 0; t < candidatas.Count * 2 && abertas.Count < MinasNasSerras; t++)
        {
            var p = candidatas[_random.Next(candidatas.Count)];
            if (abertas.Any(a => Distancia(a, p) < 12)) continue;
            abertas.Add(p);
            mapa[p.X, p.Y] = TipoDeCelula.Mina;
        }
        _minas = abertas.Count;
        vila.Reconstruir();
        ReconciliarDepositos(vila); // cada mina ganha a sua quantidade
    }

    private int PantanosNaMata => PorArea(4);
    public int Pantanos { get; private set; }

    /// <summary>
    /// Pântanos: manchas de brejo (dá pra andar, é lugar de pesca), juncos e mangues (bloqueiam) na mata, longe da vila,
    /// das entradas e das cidades. Vale pro mundo novo e pro save antigo (só cria se ainda não houver brejo).
    /// </summary>
    private void AbrirPantanos(Andar vila)
    {
        var mapa = vila.Mapa;
        Pantanos = Contar(mapa, TipoDeCelula.Brejo) > 0 ? 1 : 0;
        if (Pantanos > 0) return;

        var feitos = new List<Posicao>();
        for (var t = 0; t < 600 && feitos.Count < PantanosNaMata; t++)
        {
            int rx = _random.Next(14, 22), ry = _random.Next(7, 12);
            var c = new Posicao(_random.Next(rx + 4, LarguraDaVila - rx - 4), _random.Next(ry + 4, AlturaDaVila - ry - 4));
            if (Distancia(c, vila.Chegada) < 70 || vila.Descidas.Keys.Any(e => Distancia(e, c) < rx + 12)
                || Cidades.Any(k => Distancia(c, Centro(k)) < rx + 25) || feitos.Any(f => Distancia(f, c) < 60)) continue;

            for (var x = -rx; x <= rx; x++)
                for (var y = -ry; y <= ry; y++)
                {
                    // borda irregular, e o miolo é mais alagado que a margem
                    var d = (double)(x * x) / (rx * rx) + (double)(y * y) / (ry * ry);
                    if (d > 0.8 + (SementeFixa(x, y) % 5) * 0.04) continue;
                    var p = new Posicao(c.X + x, c.Y + y);
                    if (!(TerrenoNatural(mapa[p.X, p.Y]) && mapa[p.X, p.Y] != TipoDeCelula.Pedra) && mapa[p.X, p.Y] != TipoDeCelula.Areia) continue;
                    var sorte = _random.Next(100);
                    mapa[p.X, p.Y] = d < 0.45
                        ? sorte < 70 ? TipoDeCelula.Brejo : sorte < 80 ? TipoDeCelula.Junco : sorte < 88 ? TipoDeCelula.Mangue : TipoDeCelula.Agua
                        : sorte < 45 ? TipoDeCelula.Brejo : sorte < 70 ? TipoDeCelula.Junco : sorte < 80 ? TipoDeCelula.Mangue : TipoDeCelula.Grama;
                }
            feitos.Add(c);
        }
        Pantanos = feitos.Count;
        vila.Reconstruir();
    }

    // sorteio fixo por posição
    private static int SementeFixa(int x, int y) => (int)(((uint)(x * 73856093) ^ (uint)(y * 19349663)) >> 7);

    private int _minas;
    public int Minas => _minas;
    private const double PorcaoDeMineradores = 0.06;

    private static int Contar(MapaDaMasmorra mapa, TipoDeCelula tipo)
    {
        var total = 0;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa[x, y] == tipo) total++;
        return total;
    }

    private static bool TerrenoNatural(TipoDeCelula c) => c is TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Arvore
        or TipoDeCelula.ArvoreFrutifera or TipoDeCelula.Pedra;

    /// <summary>Um rio serpenteia de norte a sul, a oeste da vila, com pontes de tempos em tempos.</summary>
    private void CavarRio(Andar vila)
    {
        var mapa = vila.Mapa;
        var fase = _random.NextDouble() * Math.Tau;
        for (var y = 1; y < mapa.Altura - 1; y++)
        {
            var margem = vila.Chegada.X - 80 + (int)Math.Round(8 * Math.Sin(y / 19.0 + fase) + 3 * Math.Sin(y / 7.0));
            var ponte = y % 40 is 20 or 21;
            for (var x = margem; x < margem + 4; x++)
                if (TerrenoNatural(mapa[x, y]) || mapa[x, y] is TipoDeCelula.Chao or TipoDeCelula.Agua)
                    mapa[x, y] = ponte ? TipoDeCelula.Ponte : TipoDeCelula.Agua;
        }
    }

    private void AbrirEstrada(Andar vila, Posicao entrada)
    {
        foreach (var p in Rota(entrada, vila.Chegada))
        {
            Pavimentar(vila.Mapa, p.X, p.Y);
            Pavimentar(vila.Mapa, p.X + 1, p.Y);
        }
    }

    /// <summary>
    /// O caminho mais barato de um ponto a outro da superfície: contorna construções, evita pedra e água
    /// (onde a estrada passa por água vira ponte) e aproveita a estrada que já existe. Vazio se não houver.
    /// </summary>
    private List<Posicao> Rota(Posicao de, Posicao para)
    {
        var inicio = System.Diagnostics.Stopwatch.GetTimestamp();
        try { return RotaInterna(de, para); }
        finally { TicksDeRota += System.Diagnostics.Stopwatch.GetTimestamp() - inicio; ChamadasDeRota++; }
    }

    /// <summary>Quanto as buscas de rota custaram desde que o processo subiu (só serve pra medir).</summary>
    public static long TicksDeRota, ChamadasDeRota;

    private List<Posicao> RotaInterna(Posicao de, Posicao para)
    {
        var mapa = Andares[0].Mapa;
        var custo = new int[LarguraDaVila * AlturaDaVila];
        var veioDe = new Posicao[LarguraDaVila * AlturaDaVila];
        Array.Fill(custo, int.MaxValue);
        int Indice(Posicao p) => p.Y * LarguraDaVila + p.X;
        var fila = new PriorityQueue<Posicao, int>();
        custo[Indice(de)] = 0;
        fila.Enqueue(de, 0);

        while (fila.TryDequeue(out var atual, out var prioridade))
        {
            if (atual == para) break;
            var gasto = custo[Indice(atual)];
            // a prioridade já inclui a estimativa do que falta (A*), que torna a busca bem mais curta
            if (prioridade > gasto + Distancia(atual, para) * 5) continue;
            foreach (var lado in Lados)
            {
                var n = atual + lado;
                int passo = mapa[n.X, n.Y] switch
                {
                    TipoDeCelula.Estrada or TipoDeCelula.Ponte => 5,
                    TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Chao or TipoDeCelula.Flor or TipoDeCelula.Areia => 10,
                    TipoDeCelula.Duna or TipoDeCelula.Oasis or TipoDeCelula.Cipo or TipoDeCelula.Lama => 12,
                    TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera => 18,
                    TipoDeCelula.Agua => 40,
                    TipoDeCelula.Pedra => 60,
                    _ => 0
                };
                if (passo == 0 && n != para) continue;
                // um pouco de irregularidade, senão a estrada sai em linha reta
                var total = gasto + passo + (n.X * 7 + n.Y * 13) % 5;
                if (total >= custo[Indice(n)]) continue;
                custo[Indice(n)] = total;
                veioDe[Indice(n)] = atual;
                fila.Enqueue(n, total + Distancia(n, para) * 5);
            }
        }

        var caminho = new List<Posicao>();
        if (custo[Indice(para)] == int.MaxValue) return caminho;
        for (var p = para; p != de; p = veioDe[Indice(p)]) caminho.Add(p);
        caminho.Reverse();
        return caminho;
    }

    private static void Pavimentar(MapaDaMasmorra mapa, int x, int y)
    {
        if (mapa[x, y] == TipoDeCelula.Agua) mapa[x, y] = TipoDeCelula.Ponte;
        else if (TerrenoNatural(mapa[x, y])) mapa[x, y] = TipoDeCelula.Estrada;
    }

    private void FazerPraias(MapaDaMasmorra mapa)
    {
        for (var x = 1; x < mapa.Largura - 1; x++)
            for (var y = 1; y < mapa.Altura - 1; y++)
                if (mapa[x, y] is TipoDeCelula.Grama or TipoDeCelula.Terra && Lados.Any(l => mapa[x + l.X, y + l.Y] == TipoDeCelula.Agua))
                    mapa[x, y] = TipoDeCelula.Areia;
    }

    /// <summary>Um canto livre da mata, longe da vila e das masmorras, onde não há ninguém.</summary>
    private Posicao? ClareiraNaMata(int largura, int altura)
    {
        var vila = Andares[0];
        for (var t = 0; t < 300; t++)
        {
            int x = _random.Next(3, LarguraDaVila - largura - 3), y = _random.Next(3, AlturaDaVila - altura - 3);
            var centro = new Posicao(x + largura / 2, y + altura / 2);
            if (Distancia(centro, vila.Chegada) < 80 || vila.Descidas.Keys.Any(e => Distancia(centro, e) < 14)
                || Cidades.Any(c => Distancia(centro, Centro(c)) < 40)) continue;

            var livre = true;
            for (var i = -1; i <= largura && livre; i++)
                for (var j = -1; j <= altura && livre; j++)
                    livre = vila.Mapa[x + i, y + j] is TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera;
            bool Dentro(Posicao p) => p.X >= x && p.X < x + largura && p.Y >= y && p.Y < y + altura;
            if (livre && !Habitantes.Any(h => h.Andar == 0 && Dentro(h.Posicao)) && !Monstros[0].Any(m => Dentro(m.Posicao)))
                return new Posicao(x, y);
        }
        return null;
    }

    private void ErguerRuina()
    {
        const int largura = 9, altura = 5;
        if (ClareiraNaMata(largura, altura) is not { } p) return;
        var mapa = Andares[0].Mapa;
        for (var i = 0; i < largura; i++)
            for (var j = 0; j < altura; j++)
            {
                var borda = i == 0 || j == 0 || i == largura - 1 || j == altura - 1;
                // o meio de cada lado fica sempre aberto, pra o tesouro nunca ficar trancado
                var muro = borda && i != largura / 2 && j != altura / 2 && _random.Next(4) != 0;
                mapa[p.X + i, p.Y + j] = muro ? TipoDeCelula.ParedeDecorada : _random.Next(9) == 0 ? TipoDeCelula.Ossos : TipoDeCelula.Chao;
            }
        mapa[p.X + largura / 2, p.Y + altura / 2] = TipoDeCelula.Bau;
    }

    private void ErguerCirculo()
    {
        if (ClareiraNaMata(11, 7) is not { } p) return;
        var mapa = Andares[0].Mapa;
        for (var i = 0; i < 11; i++)
            for (var j = 0; j < 7; j++)
                mapa[p.X + i, p.Y + j] = TipoDeCelula.Grama;
        foreach (var (x, y) in new[] { (5, 0), (5, 6), (0, 3), (10, 3), (2, 1), (8, 1), (2, 5), (8, 5) })
            mapa[p.X + x, p.Y + y] = TipoDeCelula.Pedra;
        mapa[p.X + 5, p.Y + 3] = TipoDeCelula.Altar;
    }

    private void Semeadura(Andar vila)
    {
        var centro = new Posicao(_random.Next(6, LarguraDaVila - 6), _random.Next(5, AlturaDaVila - 5));
        int rx = _random.Next(2, 6), ry = _random.Next(1, 4);
        for (var x = -rx; x <= rx; x++)
            for (var y = -ry; y <= ry; y++)
                if (x * x * ry * ry + y * y * rx * rx <= rx * rx * ry * ry && _random.Next(3) != 0
                    && vila.Mapa[centro.X + x, centro.Y + y] is TipoDeCelula.Grama or TipoDeCelula.Terra)
                    vila.Mapa[centro.X + x, centro.Y + y] = TipoDeCelula.Flor;
    }

    private void AlagarCaverna(Andar caverna)
    {
        for (var i = 0; i < LagosPorCaverna; i++)
        {
            if (SortearChao(caverna.Mapa, caverna.Chegada, 14) is not { } c) continue;
            int rx = _random.Next(3, 7), ry = _random.Next(2, 5);
            for (var x = -rx; x <= rx; x++)
                for (var y = -ry; y <= ry; y++)
                    if (x * x * ry * ry + y * y * rx * rx <= rx * rx * ry * ry && caverna.Mapa[c.X + x, c.Y + y] == TipoDeCelula.Chao)
                        caverna.Mapa[c.X + x, c.Y + y] = TipoDeCelula.Agua;
        }
    }

    /// <summary>De vez em quando aparece tesouro novo numa das ruínas.</summary>
    private void ReporTesouroDasRuinas()
    {
        var mapa = Andares[0].Mapa;
        if (_random.Next(4) != 0 || Contar(mapa, TipoDeCelula.Bau) >= RuinasNaMata + _tesourosDeBioma.Count) return;

        var cantos = new List<Posicao>();
        for (var x = 1; x < LarguraDaVila - 1; x++)
            for (var y = 1; y < AlturaDaVila - 1; y++)
                if (mapa[x, y] == TipoDeCelula.Chao && Lados.Any(l => mapa[x + l.X, y + l.Y] == TipoDeCelula.ParedeDecorada))
                    cantos.Add(new Posicao(x, y));
        if (cantos.Count == 0) return;

        var p = cantos[_random.Next(cantos.Count)];
        mapa[p.X, p.Y] = TipoDeCelula.Bau;
    }
}
