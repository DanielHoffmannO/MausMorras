using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>As obras grandes, pagas com o tesouro, que levam a cidade de vila a reino.</summary>
public sealed partial class Mundo
{
    private const int PrecoDaBiblioteca = 800, PrecoDaEstatua = 1500, PrecoDoCastelo = 4000, PrecoDaCasaDePedra = 40;

    public bool TemBiblioteca { get; private set; }
    public bool TemEstatua { get; private set; }
    public bool TemCastelo { get; private set; }
    public int CasasDePedra { get; private set; }

    private bool TemFortaleza => TemMuralha && TemTemplo;

    private bool TemHeroi => Memoria.Count > 0 || Habitantes.Any(h => h.Titulo is not null);

    /// <summary>
    /// Quanto do tesouro fica guardado pra próxima obra grande, assim que ela está liberada. Sem isso as festas
    /// e as casas de pedra gastam tudo e o castelo nunca sai.
    /// </summary>
    private int Reserva =>
        !TemBiblioteca ? Casas >= 60 ? PrecoDaBiblioteca : 0
        : !TemEstatua ? TemHeroi ? PrecoDaEstatua : 0
        : !TemCastelo && TemFortaleza && Casas >= 100 ? PrecoDoCastelo : 0;

    /// <summary>Uma frase pra tela: qual é a próxima grande obra e o que falta.</summary>
    public string ProximaObra
    {
        get
        {
            if (!TemBiblioteca) return Pedido("Biblioteca", Casas >= 60, "60 casas", PrecoDaBiblioteca);
            if (!TemEstatua) return Pedido("Estátua dos heróis", TemHeroi, "um herói", PrecoDaEstatua);
            if (!TemCastelo) return Pedido("Castelo", TemFortaleza && Casas >= 100, "fortaleza e 100 casas", PrecoDoCastelo);
            return "o reino está completo";
        }
    }

    private string Pedido(string obra, bool pronto, string exigencia, int preco) =>
        !pronto ? $"{obra}: precisa de {exigencia}" : Tesouro >= preco ? $"{obra}: só falta madeira" : $"{obra}: tesouro {Tesouro}/{preco}";

    /// <summary>Calcula o que já existe no mapa; chamado ao carregar um save.</summary>
    private void ReconhecerObras()
    {
        var mapa = Andares[0].Mapa;
        TemBiblioteca = Contar(mapa, TipoDeCelula.Biblioteca) > 0;
        TemEstatua = Contar(mapa, TipoDeCelula.Estatua) > 0;
        TemCastelo = Contar(mapa, TipoDeCelula.Castelo) > 0;
        CasasDePedra = Contar(mapa, TipoDeCelula.CasaDePedra) / 4;
    }

    /// <summary>Quanto cada obra custa e que espaço ocupa: (largura, altura, madeira, tesouro).</summary>
    private static (int Largura, int Altura, int Madeira, int Tesouro)? ObraCara(TipoDeCelula tipo) => tipo switch
    {
        TipoDeCelula.Biblioteca => (5, 3, 150, PrecoDaBiblioteca),
        TipoDeCelula.Estatua => (1, 1, 50, PrecoDaEstatua),
        TipoDeCelula.Castelo => (9, 5, 400, PrecoDoCastelo),
        _ => null
    };

    private bool JaExiste(TipoDeCelula tipo) => tipo switch
    {
        TipoDeCelula.Biblioteca => TemBiblioteca,
        TipoDeCelula.Estatua => TemEstatua,
        TipoDeCelula.Castelo => TemCastelo,
        _ => false
    };

    /// <summary>Ergue uma obra grande se há madeira, tesouro e terreno; devolve se conseguiu.</summary>
    private bool ErguerCaro(TipoDeCelula tipo, Posicao? ondeFor = null)
    {
        if (ObraCara(tipo) is not var (largura, altura, madeira, tesouro)) return false;
        if (Madeira < madeira || Tesouro < tesouro) return false;
        var onde = ondeFor ?? (tipo == TipoDeCelula.Estatua ? Terreno(1, 1, 6, 16) : Terreno(largura, altura, 10, 44));
        if (onde is not { } p) return false;

        Edificar(tipo, p);
        Madeira -= madeira;
        Gastar(Fonte.Obras, tesouro);
        switch (tipo)
        {
            case TipoDeCelula.Biblioteca: TemBiblioteca = true; Anotar("++ A biblioteca abre: o povo aprende mais depressa.", _ultimaObra); break;
            case TipoDeCelula.Estatua: TemEstatua = true; Anotar("++ Uma estátua homenageia os heróis; as caravanas trazem mais.", _ultimaObra); break;
            case TipoDeCelula.Castelo: TemCastelo = true; Anotar("++ O CASTELO fica pronto: a vila agora é um reino!", _ultimaObra); break;
        }
        return true;
    }

    private void EdificarObraCara(TipoDeCelula tipo, Posicao p)
    {
        if (tipo == TipoDeCelula.Estatua) { Preencher(p, 1, 1, (_, _) => tipo); return; }
        if (tipo != TipoDeCelula.Castelo) return;

        // muralha em volta, quatro torres nos cantos que atiram, um portão embaixo e o torreão no meio
        Preencher(p, 9, 5, (i, j) =>
        {
            var canto = i is 0 or 8 && j is 0 or 4;
            if (canto) return TipoDeCelula.Torre;
            if (j == 4 && i == 4) return TipoDeCelula.Chao;
            if (i is 0 or 8 || j is 0 or 4) return TipoDeCelula.Muralha;
            return i is >= 2 and <= 6 && j == 2 ? TipoDeCelula.Castelo : TipoDeCelula.Chao;
        });
        foreach (var (x, y) in new[] { (0, 0), (8, 0), (0, 4), (8, 4) }) PosicoesDasTorres.Add(new Posicao(p.X + x, p.Y + y));
    }

    /// <summary>Uma vez por dia, com a cidade crescida, algumas casas de madeira viram casas de pedra.</summary>
    private void MelhorarCasas()
    {
        if (!(TemTaverna && TemFerraria) || Tesouro < 200 + ReservaAutomatica) return;

        var mapa = Andares[0].Mapa;
        var praca = Andares[0].Chegada;
        var sozinhas = new List<Posicao>();
        for (var x = praca.X - 80; x <= praca.X + 80; x++)
            for (var y = praca.Y - 55; y <= praca.Y + 55; y++)
                if (EhCasaSozinha(mapa, x, y)) sozinhas.Add(new Posicao(x, y));

        for (var i = 0; i < 3 && sozinhas.Count > 0 && PodeGastarAuto(PrecoDaCasaDePedra, Fonte.Casas); i++)
        {
            var escolhida = _random.Next(sozinhas.Count);
            var p = sozinhas[escolhida];
            sozinhas.RemoveAt(escolhida);
            Preencher(p, 2, 2, (_, _) => TipoDeCelula.CasaDePedra);
            Gastar(Fonte.Casas, PrecoDaCasaDePedra);
            if (++CasasDePedra % 20 == 0) Anotar($"++ A vila já tem {CasasDePedra} casas de pedra.", Em(0, p));
        }
    }

    /// <summary>Um bloco de 2×2 de casa com folga em volta é uma casa comum; os prédios grandes não têm esse formato.</summary>
    private static bool EhCasaSozinha(MapaDaMasmorra mapa, int x, int y) =>
        mapa[x, y] == TipoDeCelula.Casa && mapa[x + 1, y] == TipoDeCelula.Casa && mapa[x, y + 1] == TipoDeCelula.Casa && mapa[x + 1, y + 1] == TipoDeCelula.Casa
        && new[] { (-1, 0), (-1, 1), (2, 0), (2, 1), (0, -1), (1, -1), (0, 2), (1, 2) }.All(d => mapa[x + d.Item1, y + d.Item2] != TipoDeCelula.Casa);
}
