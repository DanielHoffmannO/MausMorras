using Mausmorras.Nucleo.Geracao;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Uma masmorra de mata com um gigante no fundo (a Gruta Gelada em <c>Mundo.Gelo.cs</c>, o Vulcão em <c>Mundo.Lava.cs</c>):
/// o que as duas têm de igual (abrir a boca na vila, gerar os andares, marcar o caminho das expedições, fazer o gigante renascer)
/// está aqui; cada uma só diz o que muda (id, sítios, visual, bichos, textos).
/// </summary>
internal sealed record MasmorraDeGigante(
    int Id, string PrefixoDosAndares, int Andares, (int X, int Y)[] Sitios, Especie Gigante, int CiclosParaOutro,
    Action<MapaDaMasmorra, Posicao, Posicao?> Visual, Func<Mundo, int, Especie> BichoDaProfundidade,
    Func<Andar, bool> NoCaminho, Action<Andar> MarcarNoCaminho, Func<Andar, HashSet<Posicao>> Escadas, Alvo Alvo,
    string Marchando, string Descoberta, string Renasceu, string NomeDoGigante, int PeriodoDaCaca, int RestoDaCaca);

public sealed partial class Mundo
{
    /// <summary>As masmorras de gigante, na ordem em que são abertas (e em que as expedições as escolhem).</summary>
    private static MasmorraDeGigante[] MasmorrasDeGigante => _masmorrasDeGigante ??= [Gruta, Vulcao]; // preguiçoso: Gruta e Vulcao são campos de outros arquivos parciais
    private static MasmorraDeGigante[]? _masmorrasDeGigante;

    /// <summary>As masmorras de gigante cujo anúncio de descoberta ainda não saiu no registro.</summary>
    private readonly HashSet<int> _masmorrasNovas = new();

    private static MasmorraDeGigante? MasmorraDeGiganteDe(Andar andar) => MasmorrasDeGigante.FirstOrDefault(g => g.Id == andar.Masmorra);

    /// <summary>Onde fica a boca da masmorra na vila (null se ela não existe).</summary>
    private Posicao? Boca(MasmorraDeGigante g) => Andares.FirstOrDefault(a => a.Masmorra == g.Id && a.Profundidade == 1) is { } d ? d.NoPai : null;

    /// <summary>Dá pra chegar andando da praça até a boca da masmorra?</summary>
    private bool Alcancavel(MasmorraDeGigante g) =>
        Boca(g) is { } boca && CalcularAlcancaveis(Andares[0].Mapa, Andares[0].Chegada).Contains(boca);

    /// <summary>Cria a masmorra se ainda não existe (num save antigo, ao carregar) e (re)marca por onde as expedições chegam até ela.</summary>
    private void PrepararMasmorraDeGigante(MasmorraDeGigante g, bool povoar)
    {
        if (!Andares.Any(a => a.Masmorra == g.Id)) GerarMasmorraDeGigante(g, povoar);
        MarcarCaminho(g);
    }

    private void GerarMasmorraDeGigante(MasmorraDeGigante g, bool povoar)
    {
        var vila = Andares[0];
        if (EscolherBoca(g, vila) is not { } entrada) return; // sem lugar na vila: o jogo segue sem a masmorra

        foreach (var p in Quadrado(entrada, 3))
            if (vila.Mapa.DentroDosLimites(p.X, p.Y)) vila.Mapa[p.X, p.Y] = TipoDeCelula.Chao;
        vila.Mapa[entrada.X, entrada.Y] = TipoDeCelula.EntradaMasmorra;
        AbrirEstrada(vila, entrada);
        vila.Reconstruir();

        var pai = vila;
        var noPai = entrada;
        for (var d = 1; d <= g.Andares; d++)
        {
            var (mapa, chegada, escada) = GerarCaverna(d, ultimo: d == g.Andares);
            Povoar(mapa, d, chegada);
            g.Visual(mapa, chegada, escada);

            var andar = new Andar(Andares.Count, $"{g.PrefixoDosAndares}{d}", d, g.Id, mapa, chegada) { Pai = pai.Indice, NoPai = noPai };
            Andares.Add(andar);
            Monstros.Add(new List<Monstro>());
            _temAcampamento.Add(false);
            pai.Descidas[noPai] = andar.Indice;

            pai = andar;
            if (escada is { } e) noPai = e;
        }

        var fundo = Andares.Count - 1;
        Monstros[fundo].Add(NovoGigante(g, fundo));
        if (povoar)
            for (var n = fundo - g.Andares + 1; n <= fundo; n++)
                for (var i = 0; i < LotacaoDe(Andares[n].Profundidade); i++) NascerMonstro(n);
        _masmorrasNovas.Add(g.Id);
        AtualizarDescidas();
    }

    private Monstro NovoGigante(MasmorraDeGigante g, int andarIndice)
    {
        var andar = Andares[andarIndice];
        for (var t = 0; t < 300; t++)
        {
            var p = new Posicao(_random.Next(andar.Mapa.Largura), _random.Next(andar.Mapa.Altura));
            if (andar.Mapa.EhCaminhavel(p) && Distancia(p, andar.Chegada) >= 40) return Monstro.Criar(g.Gigante, p, Ameaca);
        }
        return Monstro.Criar(g.Gigante, andar.Chegada + new Posicao(1, 0), Ameaca);
    }

    /// <summary>Um lugar da mata, longe da praça, das outras bocas e das cidades, onde dá pra abrir a masmorra sem derrubar nada.</summary>
    private Posicao? EscolherBoca(MasmorraDeGigante g, Andar vila)
    {
        var praca = vila.Chegada;
        foreach (var (dx, dy) in g.Sitios)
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

    /// <summary>Marca, do alto até a masmorra, as escadas que uma expedição contra o gigante precisa pegar.</summary>
    private void MarcarCaminho(MasmorraDeGigante g)
    {
        var fundo = Andares.LastOrDefault(a => a.Masmorra == g.Id);
        if (fundo is null) return;
        for (var a = fundo; a.Pai is { } paiIndice; a = Andares[paiIndice])
        {
            var pai = Andares[paiIndice];
            g.MarcarNoCaminho(pai);
            g.Escadas(pai).Add(a.NoPai);
        }
    }

    private void MarcharParaMasmorraDeGigante(MasmorraDeGigante g, Habitante h, Andar andar)
    {
        if (!g.NoCaminho(andar)) { h.Acao = "marchando pro chefe"; Subir(h, andar); return; }
        h.Acao = g.Marchando;
        if (g.Escadas(andar).Contains(h.Posicao)) DescerPelaCorda(h, andar.Descidas[h.Posicao]);
        else if (!Caminhar(h, andar, g.Alvo)) h.Expedicao = false;
    }

    /// <summary>De tempos em tempos um novo gigante se forma no fundo da masmorra, se o anterior caiu.</summary>
    private void AvancarMasmorraDeGigante(MasmorraDeGigante g)
    {
        var fundo = Andares.LastOrDefault(a => a.Masmorra == g.Id);
        if (fundo is null) return;
        if (_masmorrasNovas.Remove(g.Id)) Anotar(g.Descoberta, Em(0, Boca(g) ?? Andares[0].Chegada));
        if (Ciclo % g.CiclosParaOutro != 0 || Monstros[fundo.Indice].Any(m => m.Especie == g.Gigante)) return;
        Monstros[fundo.Indice].Add(NovoGigante(g, fundo.Indice));
        Anotar(g.Renasceu, Em(fundo.Indice, fundo.Chegada));
    }
}
