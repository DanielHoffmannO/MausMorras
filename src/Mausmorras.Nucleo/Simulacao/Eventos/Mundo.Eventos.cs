using System.Text.Json;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Eventos do mundo: dias especiais que ligam raramente, um de cada vez, nunca junto de invasão ou festa. Cada um tem aviso na crônica
/// e no mapa, duração, ondas e uma recompensa no fim. Lua de Sangue (noite vermelha, mais monstros e saque maior), Exército de Goblins
/// (ondas com cerco e um rei goblin), Chuva de Lodo (gosmas caem e atacam) e Dia de Vento (fogo e barcos mais rápidos).
/// Os monstros dos eventos são invasores comuns: a luta dinâmica e o fogo da vila cuidam do resto. O estado vai pro save (campos opcionais).
/// </summary>
public sealed partial class Mundo
{
    public const int LuaDeSangue = 0, ExercitoDeGoblins = 1, ChuvaDeLodo = 2, DiaDeVento = 3;
    public const int DiasEntreEventos = 10;

    public static readonly string[] NomesDosEventos = { "Lua de Sangue", "Exército de Goblins", "Chuva de Lodo", "Dia de Vento" };
    private static readonly int[] DuracaoDosEventos = { 600, 800, 600, 600 };
    // quando cada onda chega, em ciclos depois do começo do evento (o evento começa de manhã; a noite começa no ciclo 400)
    private static readonly int[][] OndasDosEventos =
    {
        new[] { 400, 470, 540 },
        new[] { 100, 250, 400, 550 },
        new[] { 30, 90, 150, 210, 270, 330, 390, 450, 510 },
        Array.Empty<int>()
    };

    /// <summary>O evento de agora (-1 = nenhum).</summary>
    public int EventoTipo { get; private set; } = -1;
    public long EventoInicio { get; private set; }
    public long EventoAte { get; private set; }
    public int EventoOnda { get; private set; }
    /// <summary>Quantos monstros caíram desde que o evento começou.</summary>
    public int EventoAbates { get; private set; }
    public int EventosFeitos { get; private set; }
    private long _eventoUltimoFim;
    private int _eventoUltimoTipo = -1;

    public bool EventoAtivo => EventoTipo >= 0;
    public bool DiaDeVentoAtivo => EventoTipo == DiaDeVento;
    public bool LuaVermelha => EventoTipo == LuaDeSangue && Noite;
    public string? NomeDoEvento => EventoAtivo ? NomesDosEventos[EventoTipo] : null;
    public int OndasDoEvento => EventoAtivo ? OndasDosEventos[EventoTipo].Length : 0;
    public long EventoRestam => EventoAtivo ? Math.Max(0, EventoAte - Ciclo) : 0;

    // o vento acelera os barcos: pesca mais vezes e traz mais peixe
    internal int SorteioDoBarco => DiaDeVentoAtivo ? 2 : 3;
    internal int GanhoDoBarco => DiaDeVentoAtivo ? 6 : 4;

    private sealed record EventosSalvos(int Tipo, long Inicio, long Ate, int Onda, int Abates, long UltimoFim, int UltimoTipo, int Feitos);

    [ModuloSalvo("eventos")]
    private EventosSalvos GravarEventos() => new(EventoTipo, EventoInicio, EventoAte, EventoOnda, EventoAbates, _eventoUltimoFim, _eventoUltimoTipo, EventosFeitos);

    [ModuloSalvo("eventos")]
    private void CarregarEventos(JsonElement? dados, Salvo legado)
    {
        // save antigo (antes de Extras): os campos estavam soltos no Salvo; save sem evento nenhum: tudo zerado
        var s = LerExtra<EventosSalvos>(dados) ?? new EventosSalvos(legado.EventoTipo ?? -1, legado.EventoInicio ?? 0, legado.EventoAte ?? 0,
            legado.EventoOnda ?? 0, legado.EventoAbates ?? 0, legado.EventoUltimoFim ?? 0, legado.EventoUltimoTipo ?? -1, legado.EventosFeitos ?? 0);
        EventoTipo = s.Tipo is >= 0 and < 4 ? s.Tipo : -1;
        (EventoInicio, EventoAte, EventoOnda, EventoAbates) = (s.Inicio, s.Ate, s.Onda, s.Abates);
        _eventoUltimoFim = s.UltimoFim;
        _eventoUltimoTipo = s.UltimoTipo;
        EventosFeitos = s.Feitos;
    }

    /// <summary>Pode ligar um evento agora? Só de manhã, em dia ímpar (as invasões são nas noites pares), longe da festa e com a vila de pé.</summary>
    internal bool PodeIniciarEvento() =>
        EventoTipo < 0 && Dia >= 9 && Dia % 2 == 1 && Dia % DiasPorEstacao != DiaDaFesta - 1
        && Ciclo - _eventoUltimoFim >= DiasEntreEventos * CiclosPorDia
        && !EmFesta && DecisaoPendente is null && Habitantes.Count >= 60
        && !Monstros[0].Any(m => m.Invasor);

    private int Guerreiras => Habitantes.Count(h => h.Oficio == Oficio.Guerreira && !h.Crianca);

    /// <summary>De manhã, às vezes (uma em três manhãs possíveis) um evento começa.</summary>
    internal void SortearEvento()
    {
        if (!PodeIniciarEvento() || _random.Next(3) != 0) return;
        var guerreiras = Guerreiras;
        var opcoes = Enumerable.Range(0, 4)
            .Where(t => t != _eventoUltimoTipo && (t is ChuvaDeLodo or DiaDeVento || guerreiras >= 8))
            .ToList();
        if (opcoes.Count == 0) return;
        IniciarEvento(opcoes[_random.Next(opcoes.Count)]);
    }

    /// <summary>Liga o evento sem sorteio nem conferência (o sorteio confere antes); serve também ao teste.</summary>
    internal void IniciarEvento(int tipo)
    {
        EventoTipo = tipo;
        EventoInicio = Ciclo;
        EventoAte = Ciclo + DuracaoDosEventos[tipo];
        EventoOnda = 0;
        EventoAbates = 0;
        Anotar(tipo switch
        {
            LuaDeSangue => "!! LUA DE SANGUE: a lua nascerá vermelha esta noite. Vêm mais monstros, mas o saque vale mais.",
            ExercitoDeGoblins => "!!! EXÉRCITO DE GOBLINS: um rei goblin marcha com as tropas em ondas e vai cercar a vila. Derrubar o rei rende um grande prêmio.",
            ChuvaDeLodo => "!! CHUVA DE LODO: gosmas caem do céu e atacam. O saque de gosma rende tesouro.",
            _ => "** DIA DE VENTO: o fogo corre mais depressa, mas os barcos voam sobre a água. **"
        }, Praca);
    }

    private void AvancarEventos()
    {
        if (EventoTipo < 0) return;
        var passou = Ciclo - EventoInicio;
        var ondas = OndasDosEventos[EventoTipo];
        while (EventoOnda < ondas.Length && passou >= ondas[EventoOnda]) ChegarOnda(EventoOnda++);
        if (Ciclo >= EventoAte) EncerrarEvento();
    }

    // --- ondas --------------------------------------------------------------------------------------

    /// <summary>Um ponto de chão livre e ligado à vila, num anel em volta da praça.</summary>
    private Posicao? PontoDeChegada(int minimo, int maximo)
    {
        var vila = Andares[0];
        for (var t = 0; t < 40; t++)
        {
            var p = NoAnel(vila.Chegada, minimo, maximo);
            if (vila.Mapa.EhCaminhavel(p) && vila.Distancia(Alvo.Subir, p) != Andar.SemCaminho) return p;
        }
        return null;
    }

    private Monstro? Chegar(Especie especie, Posicao? p, double forca = 1)
    {
        if (p is not { } onde) return null;
        var novo = Monstro.Criar(especie, onde, Ameaca * forca, invasor: true);
        Encorpar(novo, 0);
        Monstros[0].Add(novo);
        return novo;
    }

    private void ChegarOnda(int onda)
    {
        Posicao? ultimo = null;
        var quantos = 0;
        switch (EventoTipo)
        {
            case LuaDeSangue:
                // sob a lua vermelha a mata solta monstros de todos os lados
                quantos = Math.Clamp(5 + Guerreiras / 6, 6, 16);
                for (var i = 0; i < quantos; i++)
                {
                    var especie = i % 4 == 3 && onda > 0 ? Especie.Orc : Especie.Goblin;
                    if (Chegar(especie, PontoDeChegada(75, 115)) is { } m) ultimo = m.Posicao;
                }
                Anotar($"!! Sob a lua vermelha, {quantos} monstros saem da mata (onda {onda + 1} de 3).", ultimo is { } u ? Em(0, u) : Praca);
                break;
            case ExercitoDeGoblins:
                // o cerco: as tropas chegam mais perto e de todos os lados ao mesmo tempo
                quantos = 8 + onda * 2;
                for (var i = 0; i < quantos; i++)
                {
                    var especie = onda >= 1 && i % 4 == 3 ? Especie.Orc : Especie.Goblin;
                    if (Chegar(especie, PontoDeChegada(55, 85)) is { } m) ultimo = m.Posicao;
                }
                if (onda >= 1) LancarTochas(onda);
                if (onda == 3)
                {
                    var rei = Chegar(Especie.ReiGoblin, PontoDeChegada(60, 85), 1.5);
                    for (var i = 0; i < 3; i++) Chegar(Especie.Orc, rei is null ? null : PontoDeChegada(55, 85));
                    if (rei is not null) ultimo = rei.Posicao;
                    Anotar("!!! O REI GOBLIN chega com a guarda: derrubem-no!", ultimo is { } r ? Em(0, r) : Praca);
                }
                else Anotar($"!! Onda {onda + 1} de 4 do exército de goblins: {quantos} goblins cercam a vila.", ultimo is { } g ? Em(0, g) : Praca);
                break;
            case ChuvaDeLodo:
                // as gosmas caem perto de quem está na rua
                var gente = Habitantes.Where(h => h.Andar == 0 && !h.Crianca && h.Vida > 0).ToList();
                if (gente.Count == 0) break;
                for (var i = 0; i < 4; i++)
                {
                    var alvo = gente[_random.Next(gente.Count)].Posicao;
                    var p = alvo + new Posicao(_random.Next(-4, 5), _random.Next(-4, 5));
                    if (!Andares[0].Mapa.EhCaminhavel(p) || Perigosa(Andares[0].Mapa[p.X, p.Y])) continue;
                    if (Chegar(Especie.Gosma, p) is { } m) { quantos++; ultimo = m.Posicao; }
                }
                if (onda % 3 == 0 && ultimo is { } l) Anotar($"Chove lodo: {quantos} gosmas caem e atacam.", Em(0, l));
                break;
        }
    }

    /// <summary>Goblins do cerco jogam tochas na mata em volta (usa o fogo da vila; a chuva apaga).</summary>
    private void LancarTochas(int onda)
    {
        if (Clima == 1) return;
        for (var i = 0; i < onda; i++)
            if (PontoDeChegada(40, 70) is { } p) AcenderFogo(p, "Goblins do cerco jogam tochas");
    }

    // --- saque e fim --------------------------------------------------------------------------------

    private void SaquearDoEvento(Habitante h, Monstro m)
    {
        EventoAbates++;
        // sob a lua vermelha tudo rende mais: ouro no cofre e mais carga na mão
        if (LuaVermelha) { Ganhar(Fonte.Saque, 2 + ExperienciaDe(m.Especie)); h.Carga += 1; }
        if (m.Especie == Especie.Gosma) Ganhar(Fonte.Saque, 5);
        if (m.Especie == Especie.ReiGoblin) Anotar($"** {h.NomeCompleto} derruba o REI GOBLIN! O exército se desfaz. **", Em(h));
    }

    internal void EncerrarEvento()
    {
        var tipo = EventoTipo;
        var abates = EventoAbates;
        switch (tipo)
        {
            case LuaDeSangue:
                var butim = Math.Min(400, 100 + 6 * abates);
                Ganhar(Fonte.Saque, butim);
                Anotar($"** A lua vermelha se vai. A vila recolhe {butim} de tesouro do que sobrou na mata. **", Praca);
                break;
            case ExercitoDeGoblins:
                if (Monstros[0].Any(m => m.Especie == Especie.ReiGoblin))
                    Anotar("!! O exército de goblins se retira, mas o rei escapou e ainda ronda a mata.", Praca);
                else
                {
                    Ganhar(Fonte.Saque, 350); Madeira += 150; Comida += 150;
                    foreach (var h in Habitantes.Where(h => h.Oficio == Oficio.Guerreira && !h.Crianca)) GanharExperiencia(h, 3);
                    Anotar("** O exército de goblins foi vencido! Tesouro, madeira e comida tomados do acampamento deles. **", Praca);
                }
                break;
            case ChuvaDeLodo:
                var secas = Monstros[0].RemoveAll(m => m.Especie == Especie.Gosma);
                Comida += 120; Madeira += 80 + 4 * Math.Min(abates, 60);
                Anotar($"** A chuva de lodo passa{(secas > 0 ? $"; o sol seca {secas} gosmas" : "")}. O lodo adubou as lavouras: +120 de comida. **", Praca);
                break;
            default:
                var peixe = 150 + 40 * Pieres;
                Comida += peixe; Madeira += 100;
                Anotar($"** O vento amansa. Os barcos voltam cheios (+{peixe} de comida) e os galhos caídos viram +100 de madeira. **", Praca);
                break;
        }
        _eventoUltimoFim = Ciclo;
        _eventoUltimoTipo = tipo;
        EventosFeitos++;
        EventoTipo = -1;
        EventoOnda = 0;
        EventoAbates = 0;
    }
}
