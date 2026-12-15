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
    private const int AndaresDoGelo = 3, CiclosParaOutroColosso = 3000;

    private bool _geloNovo;

    /// <summary>Onde fica a boca da gruta gelada na vila (null se a gruta não existe).</summary>
    public Posicao? BocaDoGelo => Andares.FirstOrDefault(a => a.Masmorra == MasmorraDoGelo && a.Profundidade == 1) is { } d ? d.NoPai : null;

    /// <summary>Dá pra chegar andando da praça até a boca da gruta gelada?</summary>
    public bool GeloAlcancavel() =>
        BocaDoGelo is { } boca && CalcularAlcancaveis(Andares[0].Mapa, Andares[0].Chegada).Contains(boca);

    private Especie EspecieDoGelo(int profundidade) => profundidade switch
    {
        1 => _random.Next(4) == 0 ? Especie.LoboGelado : Especie.Morcego,
        2 => _random.Next(4) == 0 ? Especie.Yeti : Especie.LoboGelado,
        _ => _random.Next(2) == 0 ? Especie.Yeti : Especie.LoboGelado
    };

    /// <summary>Cria a gruta se ainda não existe e (re)marca por onde as expedições chegam até ela.</summary>
    private void PrepararGelo(bool povoar)
    {
        if (!Andares.Any(a => a.Masmorra == MasmorraDoGelo)) GerarGelo(povoar);
        MarcarCaminhoDoGelo();
    }

    private void GerarGelo(bool povoar)
    {
        var vila = Andares[0];
        if (EscolherBocaDoGelo(vila) is not { } entrada) return; // sem lugar na vila: o jogo segue sem a gruta

        foreach (var p in Quadrado(entrada, 3))
            if (vila.Mapa.DentroDosLimites(p.X, p.Y)) vila.Mapa[p.X, p.Y] = TipoDeCelula.Chao;
        vila.Mapa[entrada.X, entrada.Y] = TipoDeCelula.EntradaMasmorra;
        AbrirEstrada(vila, entrada);
        vila.Reconstruir();

        var pai = vila;
        var noPai = entrada;
        for (var d = 1; d <= AndaresDoGelo; d++)
        {
            var (mapa, salas, _) = new GeradorDeMasmorra(maxSalas: 140, larguraCorredor: 2).Gerar(LarguraDasCavernas, AlturaDasCavernas, d, _random);
            var chegada = salas[0].Centro;
            mapa[chegada.X, chegada.Y] = TipoDeCelula.SaidaParaVila;

            Posicao? escada = null;
            for (var x = 0; x < mapa.Largura; x++)
                for (var y = 0; y < mapa.Altura; y++)
                    if (mapa[x, y] == TipoDeCelula.Escada)
                    {
                        if (d == AndaresDoGelo) mapa[x, y] = TipoDeCelula.Chao;
                        else escada = new Posicao(x, y);
                    }

            Povoar(mapa, d, chegada);
            Congelar(mapa);

            var andar = new Andar(Andares.Count, $"D{d}", d, MasmorraDoGelo, mapa, chegada) { Pai = pai.Indice, NoPai = noPai };
            Andares.Add(andar);
            Monstros.Add(new List<Monstro>());
            _temAcampamento.Add(false);
            pai.Descidas[noPai] = andar.Indice;

            pai = andar;
            if (escada is { } e) noPai = e;
        }

        var fundo = Andares.Count - 1;
        Monstros[fundo].Add(NovoColosso(fundo));
        if (povoar)
            for (var n = fundo - AndaresDoGelo + 1; n <= fundo; n++)
                for (var i = 0; i < LotacaoDe(Andares[n].Profundidade); i++) NascerMonstro(n);
        _geloNovo = true;
        AtualizarDescidas();
    }

    private Monstro NovoColosso(int andarIndice)
    {
        var andar = Andares[andarIndice];
        for (var t = 0; t < 300; t++)
        {
            var p = new Posicao(_random.Next(andar.Mapa.Largura), _random.Next(andar.Mapa.Altura));
            if (andar.Mapa.EhCaminhavel(p) && Distancia(p, andar.Chegada) >= 40) return Monstro.Criar(Especie.Colosso, p, Ameaca);
        }
        return Monstro.Criar(Especie.Colosso, andar.Chegada + new Posicao(1, 0), Ameaca);
    }

    /// <summary>Um lugar da mata, longe da praça, das outras bocas e das cidades, onde dá pra abrir a gruta sem derrubar nada.</summary>
    private Posicao? EscolherBocaDoGelo(Andar vila)
    {
        var praca = vila.Chegada;
        (int X, int Y)[] sitios = { (-100, -60), (-95, -120), (110, 75), (80, 120), (-60, 110), (150, -20), (-130, 20) };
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

    private static bool Livre(TipoDeCelula c) => TerrenoNatural(c) || c is TipoDeCelula.Estrada or TipoDeCelula.Flor or TipoDeCelula.Areia or TipoDeCelula.Chao or TipoDeCelula.Agua;

    private static IEnumerable<Posicao> Quadrado(Posicao centro, int raio)
    {
        for (var x = centro.X - raio; x <= centro.X + raio; x++)
            for (var y = centro.Y - raio; y <= centro.Y + raio; y++)
                yield return new Posicao(x, y);
    }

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

    /// <summary>Marca, do alto até a gruta, as escadas que uma expedição contra o Colosso precisa pegar.</summary>
    private void MarcarCaminhoDoGelo()
    {
        var fundo = Andares.LastOrDefault(a => a.Masmorra == MasmorraDoGelo);
        if (fundo is null) return;
        for (var a = fundo; a.Pai is { } paiIndice; a = Andares[paiIndice])
        {
            var pai = Andares[paiIndice];
            pai.NoCaminhoDoGelo = true;
            pai.Gelo.Add(a.NoPai);
        }
    }

    private void MarcharParaOGelo(Habitante h, Andar andar)
    {
        if (!andar.NoCaminhoDoGelo) { h.Acao = "marchando pro chefe"; Subir(h, andar); return; }
        h.Acao = "marchando pra gruta gelada";
        if (andar.Gelo.Contains(h.Posicao)) DescerPelaCorda(h, andar.Descidas[h.Posicao]);
        else if (!Caminhar(h, andar, Alvo.Gelo)) h.Expedicao = false;
    }

    /// <summary>De tempos em tempos um novo Colosso se forma no fundo da gruta, se o anterior caiu.</summary>
    private void AvancarGelo()
    {
        var fundo = Andares.LastOrDefault(a => a.Masmorra == MasmorraDoGelo);
        if (fundo is null) return;
        if (_geloNovo)
        {
            _geloNovo = false;
            Anotar("Uma gruta gelada foi encontrada nas matas: Masmorra D, com o Colosso de Gelo no fundo.", Em(0, BocaDoGelo ?? Andares[0].Chegada));
        }
        if (Ciclo % CiclosParaOutroColosso != 0 || Monstros[fundo.Indice].Any(m => m.Especie == Especie.Colosso)) return;
        Monstros[fundo.Indice].Add(NovoColosso(fundo.Indice));
        Anotar("!! Um novo Colosso de Gelo se ergue no fundo da gruta gelada.", Em(fundo.Indice, fundo.Chegada));
    }
}
