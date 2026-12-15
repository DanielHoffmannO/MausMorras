using System.Text.Json;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>O que o depósito guarda. Só o minério é tirado hoje; a pedra fica reservada (as serras são só paisagem).</summary>
public enum TipoDeDeposito { Minerio = 0, Pedra = 1 }

/// <summary>Aberto: já é uma mina no mapa. Oculto: ninguém sabe dele. Conhecido: foi achado, mas a vila ainda não abriu.</summary>
public enum EstadoDeDeposito { Aberto = 0, Oculto = 1, Conhecido = 2 }

/// <summary>Um depósito de minério: uma posição, quanto havia e quanto resta.</summary>
public sealed class Deposito
{
    public int Id, X, Y, Restante, Inicial;
    public TipoDeDeposito Tipo;
    public EstadoDeDeposito Estado;
    public bool Avisou;
    public Posicao Posicao => new(X, Y);
}

/// <summary>
/// Recursos finitos: cada mina tem uma quantidade e se esgota. A vila abre jazidas novas, cada vez mais longe e mais ricas.
/// Madeira, caça, peixe e frutas continuam renováveis.
/// </summary>
public sealed partial class Mundo
{
    private const int MinerioBase = 6000, MinerioPorPasso = 100;
    private const int ReservaMinimaDeMinerio = 4000, AlcanceDaReserva = 260, CustoMadeiraDaMina = 80, CustoTesouroDaMina = 100;
    private const int DiasParaExploradores = 2, DiasParaAbrirDeGraca = 3, DistanciaMinimaDeJazida = 40, AfastamentoEntreJazidas = 12;
    private const int RaioDeDescoberta = 14;

    private readonly List<Deposito> _depositos = new();
    private readonly Dictionary<int, Deposito> _depositoNaCelula = new();
    private readonly Random _sorteioDeDepositos = new(8421);
    private int _proximoDeposito = 1, _jazidaEmViagem;
    private long _jazidaChegaEm, _precisaDesde = -1, _proximaGeracaoDeJazidas;
    private bool _exploradoresAvisados, _depositosIniciados;

    public IReadOnlyList<Deposito> Depositos => _depositos;
    internal bool ProcurandoJazida => _jazidaEmViagem != 0;
    private int JazidasOcultasNoInicio => Math.Max(3, PorArea(6));
    private int ChaveDeCelula(int x, int y) => y * LarguraDaVila + x;

    /// <summary>Quanto minério um depósito tem a essa distância da praça: mais longe, mais rico (e cada um varia).</summary>
    private int RiquezaDoDeposito(int distancia)
    {
        var fator = 0.8 + _sorteioDeDepositos.NextDouble() * 0.7;
        return Math.Max(3000, (int)((MinerioBase + distancia * MinerioPorPasso) * fator) / 100 * 100);
    }

    internal string NomeDoDeposito(Deposito d)
    {
        var c = Andares[0].Chegada;
        double dx = d.X - c.X, dy = d.Y - c.Y;
        var setor = (int)Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)); // 0 = leste, 2 = sul (y cresce pra baixo)
        var rumo = (((setor % 8) + 8) % 8) switch { 0 => "leste", 1 => "sudeste", 2 => "sul", 3 => "sudoeste", 4 => "oeste", 5 => "noroeste", 6 => "norte", _ => "nordeste" };
        return $"{rumo} nº{d.Id}";
    }

    // --- registro (mundo novo, save antigo) ---------------------------------------------------

    /// <summary>
    /// Toda mina do mapa tem um depósito (mundo novo e save antigo, que não tinha quantidade); na primeira vez também
    /// nascem as jazidas ocultas, que a vila acha e abre quando as minas esgotam. Não mexe no sorteio do mundo.
    /// </summary>
    private void ReconciliarDepositos(Andar vila)
    {
        var mapa = vila.Mapa;
        // depósito aberto cuja célula não é mais mina (obra, incêndio...) some
        foreach (var d in _depositos.Where(d => d.Estado == EstadoDeDeposito.Aberto && mapa[d.X, d.Y] != TipoDeCelula.Mina).ToList()) Remover(d);
        for (var x = 1; x < mapa.Largura - 1; x++)
            for (var y = 1; y < mapa.Altura - 1; y++)
                if (mapa[x, y] == TipoDeCelula.Mina && !_depositoNaCelula.ContainsKey(ChaveDeCelula(x, y)))
                {
                    var d = new Deposito { Id = _proximoDeposito++, X = x, Y = y, Tipo = TipoDeDeposito.Minerio, Estado = EstadoDeDeposito.Aberto };
                    d.Inicial = d.Restante = RiquezaDoDeposito(Distancia(d.Posicao, vila.Chegada));
                    Registrar(d);
                }
        _minas = _depositos.Count(d => d.Estado == EstadoDeDeposito.Aberto);
        AjustarTodosOsVeios(); // mundo atual e save antigo: a jazida aparece conforme o que resta
        if (_depositosIniciados) return;
        _depositosIniciados = true;
        GerarJazidas(JazidasOcultasNoInicio, DistanciaMinimaDeJazida);
    }

    private void Registrar(Deposito d)
    {
        _depositos.Add(d);
        _depositoNaCelula[ChaveDeCelula(d.X, d.Y)] = d;
    }

    private void Remover(Deposito d)
    {
        _depositos.Remove(d);
        _depositoNaCelula.Remove(ChaveDeCelula(d.X, d.Y));
    }

    /// <summary>Esconde jazidas em beira de serra que se alcança andando, espalhadas em faixas de distância cada vez maiores.</summary>
    private void GerarJazidas(int quantas, int distanciaMinima)
    {
        var vila = Andares[0];
        var mapa = vila.Mapa;
        var alcancaveis = CalcularAlcancaveis(mapa, vila.Chegada);
        var candidatas = new List<(Posicao P, int D)>();
        for (var x = 1; x < mapa.Largura - 1; x++)
            for (var y = 1; y < mapa.Altura - 1; y++)
                if (mapa[x, y] == TipoDeCelula.Pedra && Lados.Any(l => alcancaveis.Contains(new Posicao(x + l.X, y + l.Y))))
                {
                    var p = new Posicao(x, y);
                    var dist = Distancia(p, vila.Chegada);
                    if (dist >= distanciaMinima && !PertoDeCidade(p)) candidatas.Add((p, dist));
                }
        if (candidatas.Count == 0) return;

        var maisLonge = candidatas.Max(c => c.D);
        var passo = Math.Max(10, (maisLonge - distanciaMinima) / Math.Max(1, quantas));
        for (var i = 0; i < quantas; i++)
        {
            bool Livre((Posicao P, int D) c) => !_depositos.Any(d => Distancia(d.Posicao, c.P) < AfastamentoEntreJazidas);
            var faixa = candidatas.Where(c => c.D >= distanciaMinima + i * passo && c.D < distanciaMinima + (i + 2) * passo && Livre(c)).ToList();
            if (faixa.Count == 0) faixa = candidatas.Where(Livre).ToList();
            if (faixa.Count == 0) break;
            var (p, dist) = faixa[_sorteioDeDepositos.Next(faixa.Count)];
            var d = new Deposito { Id = _proximoDeposito++, X = p.X, Y = p.Y, Tipo = TipoDeDeposito.Minerio, Estado = EstadoDeDeposito.Oculto };
            d.Inicial = d.Restante = RiquezaDoDeposito(dist);
            Registrar(d);
        }
    }

    // --- tirar minério ------------------------------------------------------------------------

    /// <summary>Cada carga que o minerador junta desconta da mina ao lado dele; zerou, a mina vira terra vazia.</summary>
    internal void ExtrairDoDeposito(Posicao junto, int quanto)
    {
        Deposito? d = null;
        foreach (var l in Lados)
            if (_depositoNaCelula.TryGetValue(ChaveDeCelula(junto.X + l.X, junto.Y + l.Y), out var c) && c.Estado == EstadoDeDeposito.Aberto) { d = c; break; }
        if (d is null) return;

        d.Restante -= quanto;
        if (d.Restante <= 0) { Esgotar(d); return; }
        AjustarVeios(d);
        if (!d.Avisou && d.Restante * 5 <= d.Inicial)
        {
            d.Avisou = true;
            Anotar($"A mina {NomeDoDeposito(d)} está quase vazia (restam {d.Restante}).", Em(0, d.Posicao));
        }
    }

    private void Esgotar(Deposito d)
    {
        var vila = Andares[0];
        Remover(d);
        vila.Mapa[d.X, d.Y] = TipoDeCelula.Terra;
        DesfazerVeios(d);
        _minas = _depositos.Count(x => x.Estado == EstadoDeDeposito.Aberto);
        vila.Reconstruir(); // os mineradores refazem o caminho até a mina mais próxima
        Anotar($"** A mina {NomeDoDeposito(d)} se esgotou. Restam {_minas} minas abertas. **", Em(0, d.Posicao));
    }

    // --- a vila reage -------------------------------------------------------------------------

    private void CuidarDosDepositos()
    {
        if (Ciclo % 50 == 7) DescobrirJazidas();
        if (Ciclo % 100 == 13) AvaliarMinas();
    }

    /// <summary>Jazida oculta só aparece depois que alguém da vila passa perto dela.</summary>
    private void DescobrirJazidas()
    {
        foreach (var d in _depositos.Where(d => d.Estado == EstadoDeDeposito.Oculto).ToList())
            if (Habitantes.Any(h => h.Andar == 0 && Distancia(h.Posicao, d.Posicao) <= RaioDeDescoberta)) Conhecer(d, "Quem passou por ali avistou");
    }

    private void Conhecer(Deposito d, string quem)
    {
        d.Estado = EstadoDeDeposito.Conhecido;
        Anotar($"{quem} uma jazida de minério: {NomeDoDeposito(d)}, a {Distancia(d.Posicao, Andares[0].Chegada)} passos da praça.", Em(0, d.Posicao));
    }

    private void AvaliarMinas()
    {
        var vila = Andares[0];
        if (_jazidaEmViagem != 0)
        {
            if (Ciclo >= _jazidaChegaEm) ConcluirAberturaDaMina();
            return;
        }

        var reserva = _depositos.Where(d => d.Estado == EstadoDeDeposito.Aberto && Distancia(d.Posicao, vila.Chegada) <= AlcanceDaReserva).Sum(d => (long)d.Restante);
        if (reserva >= ReservaMinimaDeMinerio) { _precisaDesde = -1; _exploradoresAvisados = false; return; }
        if (_precisaDesde < 0) _precisaDesde = Ciclo;
        var diasPrecisando = (Ciclo - _precisaDesde) / CiclosPorDia;

        var alvo = _depositos.Where(d => d.Estado == EstadoDeDeposito.Conhecido).OrderBy(d => Distancia(d.Posicao, vila.Chegada)).FirstOrDefault();
        if (alvo is null)
        {
            // sem jazida conhecida: exploradores saem e, passados uns dias, voltam com notícia da mais próxima
            if (!_exploradoresAvisados) { _exploradoresAvisados = true; Anotar("A vila manda exploradores procurar jazidas: as minas perto estão acabando."); }
            if (diasPrecisando < DiasParaExploradores) return;
            var oculta = _depositos.Where(d => d.Estado == EstadoDeDeposito.Oculto).OrderBy(d => Distancia(d.Posicao, vila.Chegada)).FirstOrDefault();
            if (oculta is not null) Conhecer(oculta, "Os exploradores voltam com a notícia de");
            else if (Ciclo >= _proximaGeracaoDeJazidas)
            {
                // o mapa conhecido acabou: procura-se mais longe do que já foi aberto
                _proximaGeracaoDeJazidas = Ciclo + 3L * CiclosPorDia;
                var longe = _depositos.Count == 0 ? DistanciaMinimaDeJazida : _depositos.Max(d => Distancia(d.Posicao, vila.Chegada));
                GerarJazidas(Math.Max(2, JazidasOcultasNoInicio / 3), Math.Max(DistanciaMinimaDeJazida, longe - 20));
            }
            return;
        }

        var semNada = reserva == 0 && diasPrecisando >= DiasParaAbrirDeGraca; // pra vila nunca ficar parada: sem mina nenhuma, abre-se de graça
        var podePagar = Madeira >= CustoMadeiraDaMina && Tesouro >= CustoTesouroDaMina;
        if (!podePagar && !semNada) return;
        if (podePagar) { Madeira -= CustoMadeiraDaMina; Gastar(Fonte.Obras, CustoTesouroDaMina); }

        var distancia = Distancia(alvo.Posicao, vila.Chegada);
        _jazidaEmViagem = alvo.Id;
        _jazidaChegaEm = Ciclo + 300 + distancia * 4L;
        Anotar($"A vila parte atrás de nova jazida: {NomeDoDeposito(alvo)}, a {distancia} passos da praça.", Em(0, alvo.Posicao));
    }

    private void ConcluirAberturaDaMina()
    {
        var vila = Andares[0];
        var d = _depositos.FirstOrDefault(x => x.Id == _jazidaEmViagem);
        _jazidaEmViagem = 0;
        _precisaDesde = -1;
        if (d is null || vila.Mapa[d.X, d.Y] != TipoDeCelula.Pedra) { if (d is not null) Remover(d); return; } // a pedra mudou de lugar: a próxima avaliação escolhe outra
        vila.Mapa[d.X, d.Y] = TipoDeCelula.Mina;
        d.Estado = EstadoDeDeposito.Aberto;
        AjustarVeios(d);
        _minas = _depositos.Count(x => x.Estado == EstadoDeDeposito.Aberto);
        vila.Reconstruir();
        Anotar($"** Nova mina aberta: {NomeDoDeposito(d)}, com {d.Restante} de minério. **", Em(0, d.Posicao));
    }

    // --- save ---------------------------------------------------------------------------------

    private sealed record DepositoSalvo(int Id, int X, int Y, int Tipo, int Restante, int Inicial, int Estado, bool Avisou);
    private sealed record DepositosSalvo(List<DepositoSalvo> Lista, int Proximo, long ChegaEm, int Viagem, long PrecisaDesde, bool Exploradores, long ProximaGeracao);

    [ModuloSalvo("depositos")]
    private DepositosSalvo GravarDepositos() => new(
        _depositos.OrderBy(d => d.Id).Select(d => new DepositoSalvo(d.Id, d.X, d.Y, (int)d.Tipo, d.Restante, d.Inicial, (int)d.Estado, d.Avisou)).ToList(),
        _proximoDeposito, _jazidaChegaEm, _jazidaEmViagem, _precisaDesde, _exploradoresAvisados, _proximaGeracaoDeJazidas);

    [ModuloSalvo("depositos")]
    private void CarregarDepositos(JsonElement? dados, Salvo legado)
    {
        _depositos.Clear();
        _depositoNaCelula.Clear();
        // save antigo (sem o módulo): as minas do mapa ganham quantidade em DesenharPaisagem (ReconciliarDepositos), sem resetar o mundo
        var s = LerExtra<DepositosSalvo>(dados);
        _depositosIniciados = s is not null;
        if (s is null) return;
        foreach (var d in s.Lista)
            Registrar(new Deposito { Id = d.Id, X = d.X, Y = d.Y, Tipo = (TipoDeDeposito)d.Tipo, Restante = Math.Max(1, d.Restante), Inicial = Math.Max(1, d.Inicial), Estado = (EstadoDeDeposito)d.Estado, Avisou = d.Avisou });
        (_proximoDeposito, _jazidaChegaEm, _jazidaEmViagem, _precisaDesde, _exploradoresAvisados, _proximaGeracaoDeJazidas) =
            (s.Proximo, s.ChegaEm, s.Viagem, s.PrecisaDesde, s.Exploradores, s.ProximaGeracao);
    }
}
