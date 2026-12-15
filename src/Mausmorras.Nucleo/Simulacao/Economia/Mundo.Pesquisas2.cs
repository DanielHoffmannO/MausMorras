using System.Text.Json;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Pesquisas novas (arcos, aço, muralhas reforçadas, mineração profunda) que mudam o combate e o trabalho. Entram na mesma lista e
/// no mesmo painel das pesquisas antigas (índices 3 a 6); só uma anda por vez. Os efeitos são pequenos de propósito: nenhum tira
/// força da vila, só acrescenta. O que está pronto vai no save por módulo; save antigo chega sem nenhuma pronta.
/// </summary>
public sealed partial class Mundo
{
    public const int PesquisaArcos = 3, PesquisaAco = 4, PesquisaMuralhas = 5, PesquisaMineracao = 6;
    private const int PrimeiraPesquisaNova = 3;

    private static readonly Pesquisa[] _pesquisasNovas =
    {
        new("Arcos", "As guerreiras atiram em quem está a 2 ou 3 casas antes do corpo a corpo (flecha com 55% do golpe) e as torres alcançam mais longe. Pede ferraria.", 250, 250, 4),
        new("Aço", "A forja leva armas e armaduras a níveis mais altos (mais caros); nos níveis altos o golpe e a defesa rendem mais. Pede ferraria e arados de ferro.", 100, 600, 5),
        new("Muralhas reforçadas", "As invasões queimam menos as casas e ferem 10% menos a gente na vila. Pede a muralha pronta.", 400, 200, 4),
        new("Mineração profunda", "Cada ida à mina rende uma carga a mais de vez em quando e desgasta menos a jazida. Pede aço.", 200, 400, 5),
    };

    private static Pesquisa[]? _todasAsPesquisas;
    /// <summary>As pesquisas antigas seguidas das novas (a posição é o número que vai pela rede e pelo comando).</summary>
    public static Pesquisa[] Pesquisas => _todasAsPesquisas ??= PesquisasBase.Concat(_pesquisasNovas).ToArray();

    private int _novasProntas;

    private bool PesquisaNovaPronta(int n) => n >= PrimeiraPesquisaNova && n < 31 && (_novasProntas & (1 << (n - PrimeiraPesquisaNova))) != 0;

    /// <summary>Texto do que falta para começar a pesquisa (null = pode começar). Vai pela rede para o painel.</summary>
    public string? FaltaParaPesquisar(int n) => n switch
    {
        PesquisaArcos when !TemFerraria => "Falta a ferraria.",
        PesquisaAco when !TemFerraria => "Falta a ferraria.",
        PesquisaAco when !Pesquisado(0) => "Falta pesquisar arados de ferro.",
        PesquisaMuralhas when !TemMuralha => "Falta a muralha da vila.",
        PesquisaMineracao when !Pesquisado(PesquisaAco) => "Falta pesquisar aço.",
        _ => null
    };

    private void ConcluirPesquisa(int n)
    {
        if (n < PrimeiraPesquisaNova) PesquisasProntas |= 1 << n;
        else _novasProntas |= 1 << (n - PrimeiraPesquisaNova);
        Anotar($"** Pesquisa pronta: {Pesquisas[n].Nome}. **", Praca);
        if (n >= PrimeiraPesquisaNova) Anotar("A vila já sente a diferença: " + Pesquisas[n].Efeito.Split(" Pede")[0], Praca);
    }

    // ---- arcos ----
    private const int AlcanceDoArco = 3, PausaDoArco = 4;
    private readonly Dictionary<int, long> _arcoPronto = new();

    private int AlcanceDasTorres => Pesquisado(PesquisaArcos) ? 20 : 16;
    internal int AlcanceDeTiroDasTorres => AlcanceDasTorres;

    /// <summary>Só da memória: quantas flechas as guerreiras já soltaram (os testes olham).</summary>
    public int FlechasDisparadas { get; private set; }

    /// <summary>A guerreira com saúde atira no inimigo mais perto a 2 ou 3 casas (com pausa entre as flechas). Devolve se usou o turno.</summary>
    internal bool AtirarComArco(Habitante h)
    {
        if (!Pesquisado(PesquisaArcos) || h.Crianca || h.Vida < h.VidaMaxima * 0.6) return false;
        if (h.Expedicao && h.Andar != h.AndarDaExpedicao) return false;
        if (_arcoPronto.TryGetValue(h.Id, out var pronto) && Ciclo < pronto) return false;

        var andar = Andares[h.Andar];
        if (h.Andar > 0 && andar.Profundidade <= 2 && _haInvasores && !h.Expedicao) return false;
        Monstro? alvo = null;
        var melhor = AlcanceDoArco + 1;
        foreach (var m in Monstros[h.Andar])
        {
            if (m.Especie == Especie.Unicornio || !VaiAoEncontro(h, m, h.Andar)) continue;
            var d = Distancia(m.Posicao, h.Posicao);
            if (d < 2 || d >= melhor) continue;
            melhor = d;
            alvo = m;
        }
        if (alvo is null) return false;

        _arcoPronto[h.Id] = Ciclo + PausaDoArco;
        h.Acao = $"atirando em {alvo.Nome}";
        Brilhar(h.Andar, alvo.Posicao, EfeitoBatida);
        Ferir(h, alvo, Math.Max(1, CalcularGolpe(h) * 55 / 100));
        FlechasDisparadas++;
        return true;
    }

    // ---- aço ----
    private static int LimiteAntigoDaArma(bool guerreira) => guerreira ? 14 : 6;
    private static int LimiteAntigoDaArmadura(bool guerreira) => guerreira ? 12 : 6;
    private int LimiteDaArma(bool guerreira) => LimiteAntigoDaArma(guerreira) + (Pesquisado(PesquisaAco) ? (guerreira ? 4 : 2) : 0);
    private int LimiteDaArmadura(bool guerreira) => LimiteAntigoDaArmadura(guerreira) + (Pesquisado(PesquisaAco) ? (guerreira ? 3 : 2) : 0);
    /// <summary>Os níveis além do limite de antes custam metade a mais.</summary>
    private static int PrecoDoNivel(int nivel, int limiteAntigo) => nivel >= limiteAntigo ? PrecoDaForja(nivel) * 3 / 2 : PrecoDaForja(nivel);
    private int BonusDoAcoNoGolpe(Habitante h) => Pesquisado(PesquisaAco) ? Math.Max(0, h.Arma - 10) / 2 : 0;
    private int BonusDoAcoNaDefesa(Habitante h) => Pesquisado(PesquisaAco) ? Math.Max(0, h.Armadura - 8) / 2 : 0;
    internal void ForjarParaTeste(Habitante h) => Forjar(h);
    internal int PrecoDaArmaParaTeste(int nivel, bool guerreira) => PrecoDoNivel(nivel, LimiteAntigoDaArma(guerreira));

    // ---- muralhas reforçadas ----
    private double FatorDeCasaNoFogo(TipoDeCelula c) => c == TipoDeCelula.Casa && Pesquisado(PesquisaMuralhas) ? 0.6 : 1;
    private int DanoDeInvasorNaVila(Monstro m, Habitante h, int dano) =>
        m.Invasor && h.Andar == 0 && Pesquisado(PesquisaMuralhas) ? Math.Max(1, dano * 9 / 10) : dano;
    internal int DanoDeInvasorParaTeste(Monstro m, Habitante h, int dano) => DanoDeInvasorNaVila(m, h, dano);
    internal double FatorDeCasaNoFogoParaTeste() => FatorDeCasaNoFogo(TipoDeCelula.Casa);

    // ---- mineração profunda ----
    private int _idasAMina;

    /// <summary>Quanto uma ida à mina rende em carga e quanto tira do depósito. Alternado (sem sorteio): com a pesquisa, 2 ou 3 de carga e 1 ou 2 de desgaste.</summary>
    internal (int Carga, int Desgaste) ColheitaDeMinerio()
    {
        if (!Pesquisado(PesquisaMineracao)) return (2, 2);
        var n = _idasAMina++;
        return (n % 2 == 0 ? 3 : 2, n % 3 == 0 ? 1 : 2);
    }

    // ---- save ----
    private sealed record Pesquisas2Salvo(int Prontas);

    [ModuloSalvo("pesquisas2")]
    private Pesquisas2Salvo GravarPesquisas2() => new(_novasProntas);

    [ModuloSalvo("pesquisas2")]
    private void CarregarPesquisas2(JsonElement? dados, Salvo legado)
    {
        _novasProntas = LerExtra<Pesquisas2Salvo>(dados)?.Prontas ?? 0; // save antigo: nenhuma pronta
        _arcoPronto.Clear();
        _idasAMina = 0;
        if (PesquisaAtual >= Pesquisas.Length) PesquisaAtual = -1;
    }
}

public sealed partial class Mundo
{
    // só para os testes
    internal void ZerarPausaDoArcoParaTeste() => _arcoPronto.Clear();
    internal void ConstruirParaTeste(bool ferraria, bool muralha) { TemFerraria = ferraria; TemMuralha = muralha; }
    internal void PesquisarTudoParaTeste() { TemFerraria = true; TemMuralha = true; PesquisasProntas |= 1; _novasProntas = (1 << (Pesquisas.Length - PrimeiraPesquisaNova)) - 1; }
    internal int DanoNoHabitanteParaTeste(Monstro m, Habitante h) => DanoNoHabitante(m, h);
}
