using System.Text.Json;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Moral, raiva e motivação. Cada morador tem um humor de 0 a 100 (50 é neutro) e a vila tem o humor médio dos adultos.
/// O humor anda, um pouco por dia, para um alvo (50 mais a soma das causas do momento: fome, casa, festa, luto...);
/// as notícias grandes (invasão, vitória, balada) também dão um empurrão na hora e deixam uma marca por alguns dias.
/// Os efeitos são modestos (no máximo cerca de 12% de carga, golpe e aprendizado, e uma pequena mudança em casamentos,
/// filhos e rivalidades). Humor médio da vila muito baixo vira uma decisão para o jogador: ceder, negociar ou reprimir;
/// ignorada no extremo, algumas pessoas largam a vila.
/// </summary>
public sealed partial class Mundo
{
    public const int HumorNeutro = 50, LimiteDaRaiva = 35, LimiteDoExtremo = 20;
    private const int CiclosEntreAmostras = 20, CustoDeCeder = 200, CustoDeNegociar = 60;

    /// <summary>Sorteio próprio: a moral nunca mexe na sequência de sorte do resto do mundo.</summary>
    private readonly Random _sorteioMoral = new(113);

    /// <summary>Só os testes desligam: o mundo fica como era antes da moral (para comparar o equilíbrio).</summary>
    internal bool MoralLigada { get; set; } = true;

    /// <summary>Uma notícia que pesa no ânimo de todos por alguns dias (Ate = ciclo em que acaba).</summary>
    private sealed record MarcaDeHumor(string Texto, int Valor, long Ate);

    private readonly List<MarcaDeHumor> _marcas = new();
    private double _humorMedio = HumorNeutro;
    private long _raivaDepoisDoDia, _ordemAte;

    public int Revoltas { get; private set; }
    public int PartidasPorRaiva { get; private set; }
    public int RecusasDeExpedicao { get; private set; }

    /// <summary>Verdadeiro durante o tempo em que a repressão mantém a ordem: o humor baixo pesa menos.</summary>
    public bool EmOrdem => Ciclo < _ordemAte;

    public double HumorDaVila => _humorMedio;
    public bool VilaComRaiva => _humorMedio < LimiteDaRaiva;

    /// <summary>Humor de -1 (revoltado) a +1 (radiante). Criança não conta; a repressão abafa só o lado ruim.</summary>
    internal double FatorDeHumor(Habitante h)
    {
        if (!MoralLigada || h.Crianca) return 0;
        var f = Math.Clamp((h.Humor - HumorNeutro) / 50.0, -1, 1);
        return f < 0 && EmOrdem ? f * 0.3 : f;
    }

    /// <summary>Um número inteiro ajustado pelo humor (até ±12%), arredondando por sorteio para o ajuste valer na média.</summary>
    internal int AjustarPorHumor(Habitante h, int pontos)
    {
        var f = FatorDeHumor(h);
        if (f == 0 || pontos <= 0) return pontos;
        var x = pontos * (1 + 0.12 * f);
        var baixo = (int)Math.Floor(x);
        return baixo + (_sorteioMoral.NextDouble() < x - baixo ? 1 : 0);
    }

    internal bool PerdeuOTrabalhoPorHumor(Habitante h) => FatorDeHumor(h) is var f && f < 0 && _sorteioMoral.NextDouble() < -f * 0.12;

    internal int CargaExtraPorHumor(Habitante h) => FatorDeHumor(h) is var f && f > 0 && _sorteioMoral.NextDouble() < f * 0.24 ? 1 : 0;

    private int GolpeComHumor(Habitante h, int golpe) => golpe * (100 + (int)Math.Round(10 * FatorDeHumor(h))) / 100;

    // ---- causas ----

    /// <summary>Quem está vivo e quem é pai ou mãe de alguém: montado uma vez por rodada, para a conta de família não custar caro.</summary>
    internal (HashSet<int> Vivos, HashSet<int> Pais) ContextoDaFamilia() =>
        (Habitantes.Select(h => h.Id).ToHashSet(), Habitantes.SelectMany(h => new[] { h.MaeId, h.PaiId }).Where(i => i != 0).ToHashSet());

    /// <summary>O que pesa no humor de alguém agora, com os pontos de cada coisa (positivos animam, negativos pesam).</summary>
    internal List<(string Texto, int Pontos)> CausasDe(Habitante h, (HashSet<int> Vivos, HashSet<int> Pais) familia)
    {
        var c = new List<(string, int)>();
        if (h.Fome >= 70) c.Add(("fome", -10));
        else if (h.Fome >= 50) c.Add(("fome", -4));
        else if (h.Fome < 25) c.Add(("barriga cheia", 2));
        if (Comida >= Math.Max(250, Habitantes.Count * 3)) c.Add(("comida farta", 6));
        else if (Comida < Habitantes.Count) c.Add(("despensa vazia", -6));
        if (Casas * 5 >= Habitantes.Count) c.Add(("casa pra todos", 4));
        else if (Casas * 5 < Habitantes.Count * 8 / 10) c.Add(("falta casa", -3));
        if (TemTemplo) c.Add(("templo", 4));
        if (TemTaverna) c.Add(("taverna", 2));
        if (EmFesta) c.Add(("festa", 6));
        if (h.OuviuBardo) c.Add(("música do bardo", 3));
        if (Decreto == 1) c.Add(("racionamento", -4));
        else if (Decreto == 2) c.Add(("jornada dupla", -6));
        if (Tesouro < 50) c.Add(("cofre vazio", -3));
        if (_casasEmEscombros > 0) c.Add(("casas queimadas", -4));
        if (_haInvasores) c.Add(("invasores na vila", -3));
        if (h.ConjugeId != 0 || familia.Pais.Contains(h.Id) || (h.MaeId != 0 && familia.Vivos.Contains(h.MaeId)) || (h.PaiId != 0 && familia.Vivos.Contains(h.PaiId)))
            c.Add(("em família", 3));
        if (h.RivalId != 0) c.Add(("rivalidade", -3));
        if (Dia <= h.LutoAteDia) c.Add(("luto", -10));
        if (!h.Crianca && h.Amostras >= 10)
        {
            double trabalho = h.Trabalhou / (double)h.Amostras, descanso = h.Descansou / (double)h.Amostras;
            if (trabalho >= 0.45 && descanso < 0.25) c.Add(("muito trabalho sem descanso", -4));
            else if (descanso >= 0.35) c.Add(("descanso", 3));
        }
        foreach (var m in _marcas)
            if (m.Ate > Ciclo) c.Add((m.Texto, m.Valor));
        return c;
    }

    // ---- ciclo ----

    /// <summary>A cada ciclo: de tempos em tempos olha o que cada um anda fazendo (trabalho ou descanso) e, com a vila animada, pode vir um filho a mais.</summary>
    private void AvancarMoral()
    {
        if (!MoralLigada) return;
        if (Ciclo % CiclosEntreAmostras == 7)
            foreach (var h in Habitantes)
            {
                if (h.Crianca) continue;
                h.Amostras++;
                var a = h.Acao;
                if (a.StartsWith("colhendo") || a.StartsWith("cortando") || a.StartsWith("pescando") || a.StartsWith("minerando") || a.StartsWith("treinando") || a.StartsWith("lutando") || a.StartsWith("escrevendo")) h.Trabalhou++;
                else if (a.StartsWith("dormindo") || a.StartsWith("descansando") || a.StartsWith("passeando") || a.StartsWith("comendo")) h.Descansou++;
            }
        // vila animada: um filho a mais de vez em quando (até 15% a mais de nascimentos)
        if (Ciclo % 90 == 45 && _humorMedio >= 60 && _sorteioMoral.NextDouble() < Math.Min(0.15, (_humorMedio - 55) / 150)) Procriar();
    }

    /// <summary>No fim do dia: cada humor anda 30% do caminho até o alvo, e a vila vê se há raiva.</summary>
    internal void AvancarMoralDoDia()
    {
        if (!MoralLigada) return;
        _marcas.RemoveAll(m => m.Ate <= Ciclo);
        var familia = ContextoDaFamilia();
        foreach (var h in Habitantes)
        {
            var alvo = Math.Clamp(HumorNeutro + CausasDe(h, familia).Sum(c => c.Pontos), 5, 95);
            var passo = (alvo - h.Humor) * 0.3;
            h.Humor = Math.Clamp(h.Humor + (int)Math.Round(passo, MidpointRounding.AwayFromZero), 0, 100);
            h.Trabalhou = h.Descansou = h.Amostras = 0;
            h.OuviuBardo = false;
        }
        RecalcularHumor();
        if (_humorMedio < LimiteDaRaiva && DecisaoPendente is null && Dia >= _raivaDepoisDoDia) ProporRaiva();
    }

    internal void RecalcularHumor()
    {
        double soma = 0; var n = 0;
        foreach (var h in Habitantes)
            if (!h.Crianca) { soma += h.Humor; n++; }
        _humorMedio = n == 0 ? HumorNeutro : soma / n;
    }

    // ---- notícias que mexem no ânimo ----

    /// <summary>Uma notícia boa ou ruim: metade do efeito vale na hora e o resto fica como marca por alguns dias.</summary>
    internal void Animar(string texto, int valor, int dias)
    {
        if (!MoralLigada) return;
        _marcas.RemoveAll(m => m.Texto == texto);
        _marcas.Add(new MarcaDeHumor(texto, valor, Ciclo + dias * CiclosPorDia));
        foreach (var h in Habitantes)
            if (!h.Crianca) h.Humor = Math.Clamp(h.Humor + valor / 2, 0, 100);
        RecalcularHumor();
    }

    /// <summary>Festa feita (de qualquer dos três jeitos). Se a vila estava abatida, a crônica lembra que a festa acalmou os ânimos.</summary>
    private void AnimarComFesta()
    {
        var estava = _humorMedio;
        Animar("festa na praça", 8, 3);
        if (MoralLigada && estava < 45) Anotar("** A festa acalma os ânimos na praça: o povo volta a sorrir. **", Praca);
    }

    private void AbalarComInvasao(bool horda) => Animar(horda ? "a grande horda" : "invasão sofrida", horda ? -12 : -8, 2);

    /// <summary>Quem perdeu um parente fica de luto por alguns dias; a queda de um herói abate a vila toda.</summary>
    private void LamentarMorte(Habitante morto)
    {
        if (!MoralLigada) return;
        foreach (var o in Habitantes)
        {
            if (o == morto) continue;
            var parente = o.ConjugeId == morto.Id || o.MaeId == morto.Id || o.PaiId == morto.Id || morto.MaeId == o.Id || morto.PaiId == o.Id
                || (morto.MaeId != 0 && morto.MaeId == o.MaeId);
            if (!parente) continue;
            o.Humor = Math.Max(0, o.Humor - 12);
            o.LutoAteDia = Dia + 4;
        }
        if (!morto.Crianca && (morto.Chefes > 0 || morto.Titulo is not null)) Animar("um herói caiu", -4, 2);
    }

    // ---- efeitos em outros assuntos ----

    internal bool FogeDaExpedicao(Habitante h)
    {
        if (!MoralLigada || h.Humor >= 30 || EmOrdem) return false;
        if (_sorteioMoral.NextDouble() >= (30 - h.Humor) / 30.0 * 0.5) return false;
        RecusasDeExpedicao++;
        return true;
    }

    internal bool HumorAdiaCasamento() => MoralLigada && _humorMedio < 40 && !EmOrdem && _sorteioMoral.NextDouble() < Math.Min(0.15, (45 - _humorMedio) / 100);
    internal bool HumorTrazCasamento() => MoralLigada && _humorMedio >= 60 && _sorteioMoral.NextDouble() < Math.Min(0.15, (_humorMedio - 55) / 150);
    internal bool HumorTrazRivalidade() => MoralLigada && _humorMedio < 40 && !EmOrdem && _sorteioMoral.NextDouble() < Math.Min(0.15, (45 - _humorMedio) / 100);
    internal bool HumorAdiaFilho() => MoralLigada && _humorMedio < 40 && _sorteioMoral.NextDouble() < Math.Min(0.15, (45 - _humorMedio) / 100);
    private int RivalidadesPermitidas => MaximoDeRivalidades + (MoralLigada && _humorMedio < 40 && !EmOrdem ? 1 : 0);

    // ---- raiva: a decisão do jogador ----

    /// <summary>Verdadeiro só no instante em que o prazo de uma decisão acaba (a pergunta foi ignorada).</summary>
    internal bool DecisaoExpirou { get; set; }

    internal void ProporRaiva()
    {
        Revoltas++;
        _raivaDepoisDoDia = Dia + 4;
        var humor = (int)Math.Round(_humorMedio);
        Anotar($"!! Protesto na praça: a vila está com raiva (ânimo {humor}/100).", Praca);
        Propor("Raiva na praça",
            $"O povo grita na praça (ânimo {humor}/100). Ceder custa {CustoDeCeder} de tesouro (ou de comida) e acalma a vila. Ignorar pode fazer gente ir embora.",
            "Ceder", "Outra saída",
            new PesoDaDecisao(Custa(CustoDeCeder, 0, "a vila se acalma (+8 de ânimo)", 0), Custa(0, 0, "abre mais uma escolha: negociar ou reprimir", 1, nota: "ignorar pode fazer gente ir embora")), ceder =>
            {
                if (DecisaoExpirou) { IgnorarARaiva(); return; }
                if (ceder) CederAARaiva(); else ProporNegociacao();
            });
    }

    private void ProporNegociacao()
    {
        Propor("Sem ceder",
            $"Dá para negociar (gasta {CustoDeNegociar} de tesouro, acalma um pouco e nem todos aceitam) ou reprimir: o humor cai, mas a ordem volta por uns dias.",
            "Negociar", "Reprimir",
            new PesoDaDecisao(Custa(CustoDeNegociar, 0, "acalma um pouco; nem todos aceitam", 1), Custa(0, 0, "a ordem volta por uns dias, mas o ânimo cai", 1)), negociar =>
            {
                if (DecisaoExpirou) { IgnorarARaiva(); return; }
                if (negociar) NegociarComARaiva(); else ReprimirARaiva();
            });
    }

    private void CederAARaiva()
    {
        if (Tesouro >= CustoDeCeder) Gastar(Fonte.Outros, CustoDeCeder);
        else if (Comida >= CustoDeCeder + Habitantes.Count) Comida -= CustoDeCeder;
        else { Anotar("Não há tesouro nem comida pra ceder; sobra negociar ou reprimir."); ProporNegociacao(); return; }
        _raivaDepoisDoDia = Dia + 6;
        Animar("a vila foi ouvida", 16, 4);
        Anotar("++ Você cede às exigências do povo: o ânimo sobe e a praça se acalma.", Praca);
    }

    private void NegociarComARaiva()
    {
        Gastar(Fonte.Outros, Math.Min(Tesouro, CustoDeNegociar));
        _raivaDepoisDoDia = Dia + 5;
        if (_sorteioMoral.Next(100) < 65)
        {
            Animar("acordo na praça", 12, 3);
            Anotar("++ A negociação dá certo: um acordo na praça acalma boa parte do povo.", Praca);
        }
        else
        {
            Animar("conversa que não convenceu", 3, 1);
            Anotar("A negociação não convence todos; a vila continua inquieta.", Praca);
        }
    }

    private void ReprimirARaiva()
    {
        _ordemAte = Ciclo + 6 * CiclosPorDia;
        _raivaDepoisDoDia = Dia + 6;
        Animar("repressão", -12, 5);
        Anotar("!! Você manda reprimir o protesto: a ordem volta, mas o povo fica amargo.", Praca);
    }

    /// <summary>A decisão acabou sem resposta: no extremo, uma parte da vila larga tudo e vai embora.</summary>
    private void IgnorarARaiva()
    {
        _raivaDepoisDoDia = Dia + 3;
        if (_humorMedio >= LimiteDoExtremo)
        {
            Animar("raiva sem resposta", -4, 2);
            Anotar("A raiva fica sem resposta, e a praça continua tensa.", Praca);
            return;
        }
        var quantos = Math.Clamp(Habitantes.Count / 40, 2, 6);
        var saem = Habitantes.Where(h => !h.Crianca && !h.Expedicao && h.Andar == 0).OrderBy(h => h.Humor).ThenBy(h => h.Id).Take(quantos).ToList();
        foreach (var h in saem) Habitantes.Remove(h);
        PartidasPorRaiva += saem.Count;
        Animar("gente foi embora", -4, 2);
        if (saem.Count > 0) Anotar($"!! Sem resposta à raiva, {saem.Count} pessoas largam a vila: {string.Join(", ", saem.Take(3).Select(h => h.NomeCompleto))}{(saem.Count > 3 ? "..." : "")}.", Praca);
    }

    internal void CasasQueimadasParaTeste(int n) => _casasEmEscombros = n;

    // ---- save ----

    private sealed record MarcaSalva(string Texto, int Valor, long Ate);
    private sealed record MoralSalva(List<int[]>? Gente, List<MarcaSalva>? Marcas, long? OrdemAte, long? RaivaDepoisDoDia, int? Revoltas, int? Partidas, int? Recusas);

    [ModuloSalvo("moral")]
    private MoralSalva GravarMoral() => new(
        Habitantes.Select(h => new[] { h.Id, h.Humor, (int)h.LutoAteDia }).ToList(),
        _marcas.Select(m => new MarcaSalva(m.Texto, m.Valor, m.Ate)).ToList(),
        _ordemAte, _raivaDepoisDoDia, Revoltas, PartidasPorRaiva, RecusasDeExpedicao);

    [ModuloSalvo("moral")]
    private void CarregarMoral(JsonElement? dados, Salvo legado)
    {
        var s = LerExtra<MoralSalva>(dados); // save sem o módulo: todos neutros, sem marcas
        _marcas.Clear();
        foreach (var h in Habitantes) { h.Humor = HumorNeutro; h.LutoAteDia = 0; }
        if (s is not null)
        {
            var porId = Habitantes.ToDictionary(h => h.Id);
            foreach (var g in s.Gente ?? new())
                if (g.Length >= 3 && porId.TryGetValue(g[0], out var h)) { h.Humor = Math.Clamp(g[1], 0, 100); h.LutoAteDia = g[2]; }
            foreach (var m in s.Marcas ?? new()) _marcas.Add(new MarcaDeHumor(m.Texto, m.Valor, m.Ate));
        }
        (_ordemAte, _raivaDepoisDoDia) = (s?.OrdemAte ?? 0, s?.RaivaDepoisDoDia ?? 0);
        (Revoltas, PartidasPorRaiva, RecusasDeExpedicao) = (s?.Revoltas ?? 0, s?.Partidas ?? 0, s?.Recusas ?? 0);
        RecalcularHumor();
    }

    // ---- o que a tela vê ----

    private static string Sinal(int n) => n > 0 ? $"+{n}" : $"−{-n}";

    /// <summary>Quadro do humor: a vila (número, raiva, o que mais pesa) e, no quadro completo, cada morador (humor e o que anda pesando).</summary>
    internal object QuadroDoHumor(bool completo)
    {
        if (!completo) return new { vila = (int)Math.Round(_humorMedio), raiva = VilaComRaiva, ordem = EmOrdem };
        var familia = ContextoDaFamilia();
        var gente = new Dictionary<int, object[]>();
        var soma = new Dictionary<string, int>();
        var adultos = 0;
        foreach (var h in Habitantes)
        {
            var causas = CausasDe(h, familia);
            var pesos = causas.OrderByDescending(c => Math.Abs(c.Pontos)).Take(3).Select(c => $"{c.Texto} {Sinal(c.Pontos)}");
            gente[h.Id] = new object[] { h.Humor, causas.Count == 0 ? "nada em especial" : string.Join(", ", pesos) };
            if (h.Crianca) continue;
            adultos++;
            foreach (var (texto, pontos) in causas) soma[texto] = soma.GetValueOrDefault(texto) + pontos;
        }
        var pesando = adultos == 0 ? Array.Empty<string>() : soma
            .Select(p => (Texto: p.Key, Medio: (int)Math.Round((double)p.Value / adultos)))
            .Where(p => Math.Abs(p.Medio) >= 2).OrderByDescending(p => Math.Abs(p.Medio)).Take(4)
            .Select(p => $"{p.Texto} {Sinal(p.Medio)}").ToArray();
        return new { vila = (int)Math.Round(_humorMedio), raiva = VilaComRaiva, ordem = EmOrdem, pesando, gente };
    }
}
