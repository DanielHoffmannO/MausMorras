using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Ações do menu do botão direito que precisam do servidor: chamar à praça, mandar descansar, guardar um ponto,
/// posto de guarda e demolir. Cada uma devolve se valeu (o comando em Relogio.Executar ignora o resultado).
/// </summary>
public sealed partial class Mundo
{
    public const int CiclosDeGuarda = CiclosPorDia, CiclosDoPosto = 3 * CiclosPorDia, CiclosNaPraca = CiclosPorDia / 6;
    public const int MaximoDeGuardasDoMenu = 12, GuardasPorPosto = 4;

    /// <summary>Uma convocação em andamento: quem foi mandado a um ponto e fica lá até o fim do prazo.</summary>
    public sealed record Chamado(int Id, int Tipo, int Andar, int X, int Y, long Ate)
    {
        public const int Guarda = 0, Praca = 1;
    }

    private readonly Dictionary<int, Chamado> _chamados = new();

    public IReadOnlyCollection<Chamado> Chamados => _chamados.Values;

    private sealed record AcoesDoMenuSalvo(List<Chamado> Chamados);

    [ModuloSalvo("acoesmenu")]
    private AcoesDoMenuSalvo GravarAcoesDoMenu() => new(_chamados.Values.Where(c => Habitantes.Any(h => h.Id == c.Id)).OrderBy(c => c.Id).ToList());

    [ModuloSalvo("acoesmenu")]
    private void CarregarAcoesDoMenu(System.Text.Json.JsonElement? dados, Salvo legado)
    {
        _chamados.Clear();
        foreach (var c in LerExtra<AcoesDoMenuSalvo>(dados)?.Chamados ?? [])
            if (Habitantes.Any(h => h.Id == c.Id) && c.Andar >= 0 && c.Andar < Andares.Count) _chamados[c.Id] = c;
    }

    // --- chamar, descansar, guardar --------------------------------------------------------

    /// <summary>A pessoa vai a pé até a praça, espera um pouco e volta ao trabalho.</summary>
    public bool ChamarParaPraca(int id)
    {
        var h = Adulto(id);
        if (h is null || h.Andar != 0 || h.Expedicao || h.Vida <= 0) return false;
        var praca = Andares[0].Chegada;
        Interromper(h);
        h.Folga = 0;
        // o prazo da viagem: ao chegar, ele encurta para o tempo de espera
        _chamados[id] = new Chamado(id, Chamado.Praca, 0, praca.X, praca.Y, Ciclo + 500);
        Anotar($"(você) {h.Nome} é chamado à praça.", Em(h));
        return true;
    }

    /// <summary>Manda para casa: leva a carga, come, descansa e só volta ao trabalho curado.</summary>
    public bool MandarDescansar(int id)
    {
        var h = Adulto(id);
        if (h is null || h.Vida <= 0) return false;
        _chamados.Remove(id);
        Interromper(h);
        h.Folga = 0;
        h.Voltando = true;
        Anotar($"(você) {h.Nome} vai descansar.", Em(h));
        return true;
    }

    /// <summary>A guerreira vira guarda de um ponto por um dia, sem entrar em grupo.</summary>
    public bool GuardarAqui(int id, Posicao ponto)
    {
        var h = Adulto(id);
        if (h is null || h.Oficio != Oficio.Guerreira || h.Expedicao || h.Vida < h.VidaMaxima * 0.4) return false;
        if (!_chamados.ContainsKey(id) && GuardasDoMenu >= MaximoDeGuardasDoMenu) { Anotar($"(você) Já são {MaximoDeGuardasDoMenu} guardas de posto: não dá para mais."); return false; }
        return Postar(h, ponto, CiclosDeGuarda);
    }

    /// <summary>Chama as guerreiras livres mais perto para vigiar um ponto por três dias. Devolve quantas foram.</summary>
    public int PostoDeGuarda(Posicao ponto)
    {
        if (!Andares[0].Mapa.DentroDosLimites(ponto.X, ponto.Y)) return 0;
        var livres = GuardasDoMenu >= MaximoDeGuardasDoMenu ? 0 : MaximoDeGuardasDoMenu - GuardasDoMenu;
        var candidatas = Habitantes
            .Where(h => !h.Crianca && h.Andar == 0 && h.Oficio == Oficio.Guerreira && !h.Expedicao && h.Vida >= h.VidaMaxima * 0.6 && !_chamados.ContainsKey(h.Id))
            .OrderBy(h => Distancia(h.Posicao, ponto)).Take(Math.Min(GuardasPorPosto, livres)).ToList();
        var mandadas = 0;
        foreach (var h in candidatas)
            if (Postar(h, ponto, CiclosDoPosto, avisar: false)) mandadas++;
        if (mandadas > 0) Anotar($"(você) Posto de guarda: {mandadas} guerreiras vigiam o lugar por três dias.", Em(0, ponto));
        else Anotar("(você) Não há guerreira livre para o posto.");
        return mandadas;
    }

    private int GuardasDoMenu => _chamados.Values.Count(c => c.Tipo == Chamado.Guarda);

    private bool Postar(Habitante h, Posicao ponto, int ciclos, bool avisar = true)
    {
        var mapa = Andares[h.Andar].Mapa;
        if (!mapa.DentroDosLimites(ponto.X, ponto.Y)) return false;
        if (Distancia(h.Posicao, ponto) > 2 && Andares[h.Andar].CaminhoAte(h.Posicao, ponto).Count == 0)
        {
            if (avisar) Anotar($"(você) {h.Nome} não consegue chegar lá.", Em(h));
            return false;
        }
        Interromper(h);
        h.Folga = 0;
        _chamados[h.Id] = new Chamado(h.Id, Chamado.Guarda, h.Andar, ponto.X, ponto.Y, Ciclo + ciclos);
        if (avisar) Anotar($"(você) {h.Nome} fica de guarda no lugar.", Em(h.Andar, ponto));
        return true;
    }

    /// <summary>
    /// Chamado de dentro da rotina (Agir), depois da luta e das ordens diretas. Devolve true se a pessoa já gastou o ciclo
    /// indo ao ponto ou esperando nele. O chamado cai se o prazo acabou, se ela tem fome, vida baixa ou mudou de ofício.
    /// </summary>
    private bool CumprirChamado(Habitante h, Andar andar)
    {
        if (!_chamados.TryGetValue(h.Id, out var c)) return false;
        if (Ciclo >= c.Ate || h.Andar != c.Andar || h.Expedicao || h.Fome > 65 || h.Vida < h.VidaMaxima * 0.35 || c.Tipo == Chamado.Guarda && h.Oficio != Oficio.Guerreira)
        {
            _chamados.Remove(h.Id);
            return false;
        }
        var alvo = new Posicao(c.X, c.Y);
        if (Distancia(h.Posicao, alvo) > 2)
        {
            var caminho = andar.CaminhoAte(h.Posicao, alvo);
            if (caminho.Count == 0) { _chamados.Remove(h.Id); return false; }
            foreach (var p in caminho) h.Ordem.Enqueue(p);
            h.Acao = c.Tipo == Chamado.Praca ? "indo à praça" : "indo ao posto";
            Obedecer(h, andar);
            return true;
        }
        if (c.Tipo == Chamado.Praca && c.Ate - Ciclo > CiclosNaPraca) _chamados[h.Id] = c with { Ate = Ciclo + CiclosNaPraca };
        h.Acao = c.Tipo == Chamado.Praca ? "esperando na praça" : "de guarda no posto";
        return true;
    }

    // --- demolir ---------------------------------------------------------------------------

    private const int AlcanceDaDemolicao = 90;

    /// <summary>
    /// Derruba uma casa (de madeira ou de pedra), uma lavoura ou uma torre solta e devolve metade da madeira.
    /// Nunca mexe em castelo, muralha, templo e outros prédios únicos, nem em casas de outras cidades.
    /// </summary>
    public bool Demolir(Posicao p)
    {
        var mapa = Andares[0].Mapa;
        if (!mapa.DentroDosLimites(p.X, p.Y) || Distancia(p, Andares[0].Chegada) > AlcanceDaDemolicao) return false;
        var tipo = mapa[p.X, p.Y];
        switch (tipo)
        {
            case TipoDeCelula.Casa or TipoDeCelula.CasaDePedra:
                var canto = CantoDaCasa(mapa, p, tipo);
                if (canto is not { } c || CelulaOcupada(c.X, c.Y, 2, 2)) return false;
                Preencher(c, 2, 2, (_, _) => TipoDeCelula.Grama);
                if (tipo == TipoDeCelula.Casa) Casas = Math.Max(0, Casas - 1); else CasasDePedra = Math.Max(0, CasasDePedra - 1);
                Madeira += tipo == TipoDeCelula.Casa ? 15 : 20;
                Anotar($"(você) Uma casa é demolida: {(tipo == TipoDeCelula.Casa ? 15 : 20)} de madeira de volta.", Em(0, c));
                return true;
            case TipoDeCelula.Plantacao:
                var lavoura = RetanguloDaLavoura(mapa, p);
                if (lavoura is not { } l || CelulaOcupada(l.X, l.Y, l.L, l.A)) return false;
                Preencher(new Posicao(l.X, l.Y), l.L, l.A, (_, _) => TipoDeCelula.Grama);
                Lavouras = Math.Max(0, Lavouras - 1);
                Madeira += 10;
                Anotar("(você) Uma lavoura é desfeita: 10 de madeira de volta.", Em(0, p));
                return true;
            case TipoDeCelula.Torre when PosicoesDasTorres.Contains(p) && !TorreDeMuralha(mapa, p) && !CelulaOcupada(p.X, p.Y, 1, 1):
                Preencher(p, 1, 1, (_, _) => TipoDeCelula.Grama);
                PosicoesDasTorres.Remove(p);
                Reforcadas.Remove(p);
                Torres = Math.Max(0, Torres - 1);
                Madeira += 40;
                Anotar("(você) Uma torre é demolida: 40 de madeira de volta.", Em(0, p));
                return true;
        }
        return false;
    }

    private bool CelulaOcupada(int x, int y, int largura, int altura) =>
        Habitantes.Any(h => h.Andar == 0 && h.Posicao.X >= x && h.Posicao.X < x + largura && h.Posicao.Y >= y && h.Posicao.Y < y + altura);

    private static bool TorreDeMuralha(MapaDaMasmorra mapa, Posicao p)
    {
        for (var i = -2; i <= 2; i++)
            for (var j = -2; j <= 2; j++)
                if (mapa[p.X + i, p.Y + j] is TipoDeCelula.Muralha or TipoDeCelula.Castelo) return true;
        return false;
    }

    /// <summary>O canto de um bloco 2x2 do mesmo tipo, com folga em volta (um prédio grande não tem esse formato).</summary>
    private static Posicao? CantoDaCasa(MapaDaMasmorra mapa, Posicao p, TipoDeCelula tipo)
    {
        for (var x = p.X - 1; x <= p.X; x++)
            for (var y = p.Y - 1; y <= p.Y; y++)
            {
                if (mapa[x, y] != tipo || mapa[x + 1, y] != tipo || mapa[x, y + 1] != tipo || mapa[x + 1, y + 1] != tipo) continue;
                var solta = new[] { (-1, 0), (-1, 1), (2, 0), (2, 1), (0, -1), (1, -1), (0, 2), (1, 2) }
                    .All(d => mapa[x + d.Item1, y + d.Item2] is not (TipoDeCelula.Casa or TipoDeCelula.CasaDePedra));
                if (solta) return new Posicao(x, y);
            }
        return null;
    }

    /// <summary>Uma lavoura é um retângulo 6x2 (ou 2x6) de plantação; qualquer outra coisa não é tocada.</summary>
    private static (int X, int Y, int L, int A)? RetanguloDaLavoura(MapaDaMasmorra mapa, Posicao p)
    {
        var vistos = new HashSet<Posicao> { p };
        var fila = new Queue<Posicao>();
        fila.Enqueue(p);
        while (fila.TryDequeue(out var a) && vistos.Count <= 12)
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var n = new Posicao(a.X + dx, a.Y + dy);
                if (mapa[n.X, n.Y] == TipoDeCelula.Plantacao && vistos.Add(n)) fila.Enqueue(n);
            }
        if (vistos.Count != 12) return null;
        var (x0, x1, y0, y1) = (vistos.Min(v => v.X), vistos.Max(v => v.X), vistos.Min(v => v.Y), vistos.Max(v => v.Y));
        var (l, a2) = (x1 - x0 + 1, y1 - y0 + 1);
        return l * a2 == 12 ? (x0, y0, l, a2) : null;
    }
}
