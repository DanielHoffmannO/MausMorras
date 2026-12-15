using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Outra cidade do mapa. Os moradores dela não são simulados um a um: ela é um número que cresce,
/// e o crescimento vai aparecendo no chão.
/// </summary>
public sealed class Cidade
{
    public required string Nome { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
    public int Gente { get; set; }
    public int Casas { get; set; }
    /// <summary>0 povoado, 1 aldeia, 2 vila, 3 cidade.</summary>
    public int Estagio { get; set; }
    public bool Aliada { get; set; }
    public long RancorAte { get; set; }
    public long ProximaDiplomacia { get; set; }
}

public sealed class Caravana
{
    public required string Origem { get; init; }
    public required int Carga { get; init; }
    public required List<Posicao> Rota { get; init; }
    public int Passo { get; set; }
    public Posicao Posicao => Rota[Passo];
}

/// <summary>As cidades vizinhas: nascem, crescem, mandam caravanas e pedem ajuda.</summary>
public sealed partial class Mundo
{
    private const int GenteMaxima = 120, RaioDaCidade = 26;
    private const int ComidaDoPresente = 200;

    private static readonly string[] NomesDeCidades = { "Pedra Alta", "Porto Sereno", "Vau do Corvo", "Campo Largo", "Três Pinheiros", "Monte Claro", "Rio Manso" };
    // as quatro primeiras são as do mapa antigo; as duas últimas só cabem no mapa grande
    private static readonly (int X, int Y)[] SitiosDasCidades = { (215, 118), (-222, -128), (55, -158), (-48, 152), (390, -215), (-400, 205) };
    public static readonly string[] Estagios = { "povoado", "aldeia", "vila", "cidade" };
    private static readonly int[] GenteDoEstagio = { 0, 30, 55, 85 };

    private readonly Dictionary<string, List<Posicao>> _rotas = new();

    public List<Cidade> Cidades { get; } = new();
    public List<Caravana> Caravanas { get; } = new();

    private static Posicao Centro(Cidade c) => new(c.X, c.Y);

    private bool PertoDeCidade(Posicao p) => Cidades.Any(c => Distancia(p, Centro(c)) < RaioDaCidade);

    /// <summary>Chamado ao desenhar a paisagem, depois do rio: assim as estradas já saem com pontes.</summary>
    private void FundarVizinhas()
    {
        var nomes = NomesDeCidades.OrderBy(_ => _random.Next()).ToList();
        for (var i = 0; i < SitiosDasCidades.Length; i++)
        {
            var praca = Andares[0].Chegada;
            int cx = praca.X + SitiosDasCidades[i].X, cy = praca.Y + SitiosDasCidades[i].Y;
            if (cx < 40 || cy < 30 || cx >= LarguraDaVila - 40 || cy >= AlturaDaVila - 30) continue; // não cabe neste mapa
            var c = new Cidade { Nome = nomes[i], X = cx, Y = cy, Gente = _random.Next(12, 24) };
            Cidades.Add(c);
            AbrirTerreno(c);
        }
        foreach (var c in Cidades)
        {
            foreach (var p in Rota(Centro(c), Andares[0].Chegada)) { Pavimentar(Andares[0].Mapa, p.X, p.Y); Pavimentar(Andares[0].Mapa, p.X + 1, p.Y); }
            Urbanizar(c, casas: c.Gente / 4);
        }
    }

    private void AbrirTerreno(Cidade c)
    {
        var mapa = Andares[0].Mapa;
        for (var x = -22; x <= 22; x++)
            for (var y = -14; y <= 14; y++)
                if (x * x * 14 * 14 + y * y * 22 * 22 <= 22 * 22 * 14 * 14 && mapa[c.X + x, c.Y + y] != TipoDeCelula.Parede)
                    mapa[c.X + x, c.Y + y] = Math.Abs(x) <= 3 && Math.Abs(y) <= 2 ? TipoDeCelula.Chao : TipoDeCelula.Grama;
        mapa[c.X, c.Y] = TipoDeCelula.Fogueira;
    }

    private void Urbanizar(Cidade c, int casas)
    {
        while (c.Casas < casas && LoteNaCidade(c, 2, 2, 5, 18) is { } p)
        {
            Preencher(p, 2, 2, (_, _) => TipoDeCelula.Casa);
            c.Casas++;
        }
    }

    private Posicao? LoteNaCidade(Cidade c, int largura, int altura, int minimo, int maximo)
    {
        for (var t = 0; t < 120; t++)
        {
            int x = c.X + _random.Next(-maximo, maximo + 1), y = c.Y + _random.Next(-maximo * 2 / 3, maximo * 2 / 3 + 1);
            if (Distancia(new Posicao(x, y), Centro(c)) >= minimo && LoteLivre(x, y, largura, altura)) return new Posicao(x, y);
        }
        return null;
    }

    private void CrescerCidades()
    {
        foreach (var c in Cidades)
        {
            if (c.Gente < GenteMaxima) c.Gente += Estacao == Estacao.Inverno ? _random.Next(2) : _random.Next(1, 3);
            Urbanizar(c, casas: Math.Min(26, c.Gente / 4));
            if (c.Estagio < Estagios.Length - 1 && c.Gente >= GenteDoEstagio[c.Estagio + 1]) Promover(c);
        }
        // cada cidade manda a sua caravana de três em três dias, uma em cada dia
        for (var i = 0; i < Cidades.Count; i++)
            if (Dia % 3 == i % 3) Despachar(Cidades[i]);
    }

    private void Promover(Cidade c)
    {
        c.Estagio++;
        switch (c.Estagio)
        {
            case 1:
                for (var i = 0; i < 3; i++)
                    if (LoteNaCidade(c, 6, 2, 8, 20) is { } l) Preencher(l, 6, 2, (_, _) => TipoDeCelula.Plantacao);
                break;
            case 2:
                if (LoteNaCidade(c, 5, 3, 5, 16) is { } m) Preencher(m, 5, 3, (i, j) => i is >= 1 and <= 3 && j == 1 ? TipoDeCelula.Mercado : TipoDeCelula.Casa);
                break;
            case 3:
                if (LoteNaCidade(c, 5, 3, 5, 18) is { } t) Preencher(t, 5, 3, (i, j) => i is >= 1 and <= 3 && j == 1 ? TipoDeCelula.Templo : TipoDeCelula.Casa);
                Amuralhar(c);
                break;
        }
        Anotar($"++ {c.Nome} cresce e já é {(c.Estagio is 1 ? "uma aldeia" : c.Estagio is 2 ? "uma vila" : "uma cidade")}.", Em(0, Centro(c)));
    }

    private void Amuralhar(Cidade c)
    {
        const int meiaLargura = 23, meiaAltura = 15;
        var mapa = Andares[0].Mapa;
        for (var x = -meiaLargura; x <= meiaLargura; x++)
            for (var y = -meiaAltura; y <= meiaAltura; y++)
            {
                var borda = Math.Abs(x) == meiaLargura || Math.Abs(y) == meiaAltura;
                // portões largos no meio de cada lado
                if (!borda || Math.Abs(x) <= 3 || Math.Abs(y) <= 3) continue;
                var p = new Posicao(c.X + x, c.Y + y);
                if (mapa[p.X, p.Y] is TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Chao or TipoDeCelula.Arvore or TipoDeCelula.Flor || ChaoDeBioma(mapa[p.X, p.Y])
                    && !Habitantes.Any(h => h.Andar == 0 && h.Posicao == p))
                    mapa[p.X, p.Y] = Math.Abs(x) == meiaLargura && Math.Abs(y) == meiaAltura ? TipoDeCelula.Torre : TipoDeCelula.Muralha;
            }
        Andares[0].Reconstruir();
    }

    private void Despachar(Cidade c)
    {
        if (Caravanas.Any(v => v.Origem == c.Nome) || c.RancorAte > Ciclo) return;
        if (!_rotas.TryGetValue(c.Nome, out var rota) || rota.Any(p => !Andares[0].Mapa.EhCaminhavel(p)))
            _rotas[c.Nome] = rota = Rota(Centro(c), Andares[0].Chegada);
        if (rota.Count > 0) Caravanas.Add(new Caravana { Origem = c.Nome, Carga = c.Aliada ? c.Gente * 3 / 2 : c.Gente, Rota = rota });
    }

    private void MoverCaravanas()
    {
        foreach (var v in Caravanas.ToList())
        {
            if (Monstros[0].Any(m => Distancia(m.Posicao, v.Posicao) <= 1))
            {
                Caravanas.Remove(v);
                Anotar($"!! Monstros saqueiam a caravana de {v.Origem}.", Em(0, v.Posicao));
                continue;
            }
            if (++v.Passo < v.Rota.Count - 1) continue;

            Caravanas.Remove(v);
            // a estátua dos heróis dá fama à vila, e as caravanas vêm mais carregadas
            var comida = v.Carga * (TemEstatua ? 3 : 2);
            var tesouro = v.Carga * (TemEstatua ? 5 : 3);
            Comida += comida;
            Ganhar(Fonte.Caravanas, tesouro);
            Anotar($"A caravana de {v.Origem} chega: +{comida} comida, +{tesouro} tesouro.", Praca);
        }
    }

    /// <summary>O jogador manda comida a uma vizinha: ela cresce e retribui com uma caravana.</summary>
    public void Presentear(string nome)
    {
        if (Cidades.FirstOrDefault(c => c.Nome == nome) is not { } cidade) return;
        if (Comida < ComidaDoPresente) { Anotar($"(você) Falta comida pro presente: são {ComidaDoPresente}."); return; }

        Comida -= ComidaDoPresente;
        cidade.Gente = Math.Min(GenteMaxima, cidade.Gente + 6);
        Despachar(cidade);
        Anotar($"(você) {cidade.Nome} agradece o presente e prepara uma caravana.", Em(0, Centro(cidade)));
    }
}
