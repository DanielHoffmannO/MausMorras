using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

/// <summary>
/// O mundo inteiro: uma vila na superfície e cavernas embaixo, com uma população que vive sozinha.
/// Está dividido por assunto: geração, rotina dos habitantes, combate, sociedade (construções) e tempo.
/// </summary>
public sealed partial class Mundo
{
    public const int Populacao = 150;
    private const int MaximoDaCronica = 14;

    private readonly Random _random;
    private int _proximoId;

    public List<Andar> Andares { get; } = new();
    public List<Habitante> Habitantes { get; } = new();
    public List<List<Monstro>> Monstros { get; } = new();
    public Queue<string> Cronica { get; } = new();

    public long Ciclo { get; private set; }
    public int Comida { get; private set; } = 600;
    public int Madeira { get; private set; }
    public int Tesouro { get; private set; }
    public int Mortes { get; private set; }
    public int Abates { get; private set; }
    public int Nascimentos { get; private set; }

    public Mundo(int semente)
    {
        _random = new Random(semente);
        GerarMundo();
        for (var i = 0; i < Populacao; i++) Habitantes.Add(NovoHabitante(crianca: false));
        Anotar($"{Populacao} habitantes fundam a vila.");
    }

    /// <summary>Um ciclo da simulação.</summary>
    public void Avancar()
    {
        Ciclo++;
        ManterCampos();

        AvancarTempo();
        foreach (var h in Habitantes.ToArray()) Agir(h);
        for (var n = 0; n < Andares.Count; n++) MoverMonstros(n);
        EnterrarMortos();

        Reabastecer();
        Evoluir();
    }

    // os campos de distância são recalculados de tempos em tempos, um andar por vez, pra diluir o custo
    private void ManterCampos()
    {
        var vez = (int)(Ciclo % Andares.Count);
        var monstros = Monstros[vez];
        // na superfície, os guerreiros só saem atrás de invasores e da caça menor; gigantes e wyverns ficam pras expedições
        Andares[vez].MarcarMonstros(
            monstros.Where(m => !m.EhChefe && (vez > 0 || m.Invasor || m.Especie is Especie.Lobo or Especie.Ogro)),
            monstros.Where(m => m.EhChefe).ToList());
        if (Ciclo % 4 == 0) Andares[(int)(Ciclo / 4 % Andares.Count)].Renovar();
        if (Ciclo % 100 == 0) AtualizarDescidas();
    }

    private void EnterrarMortos()
    {
        foreach (var h in Habitantes.Where(h => h.Vida <= 0).ToList())
        {
            DeixarMarca(h);
            Habitantes.Remove(h);
            Mortes++;
            if (h.Nivel >= 3 && !h.Crianca)
                Anotar($"{h.NomeCompleto} (nível {h.Nivel}) morreu {(h.Andar == 0 ? "defendendo a vila" : $"na caverna {h.Andar}")}.");
        }
    }

    private void Reabastecer()
    {
        // quem vem de fora só aparece quando a vila está esvaziando; o resto da população vem dos filhos
        if (Ciclo % 8 == 0 && Habitantes.Count < Populacao * 0.8 && Comida >= 10)
        {
            Comida -= 10;
            Habitantes.Add(NovoHabitante(crianca: false));
        }

        if (Ciclo % 12 == 0)
            for (var n = 1; n < Andares.Count; n++)
                if (Monstros[n].Count(m => !m.EhChefe) < LotacaoDe(Andares[n].Profundidade)) NascerMonstro(n);

        if (Ciclo % 40 == 0) RepovoarSelvagens();

        if (Ciclo % 3000 == 0 && !Andares[_andarDoDragao].TemDragao)
        {
            NascerMonstro(_andarDoDragao, Especie.Dragao);
            Anotar("!! Um novo dragão desperta nas profundezas.");
        }
    }

    private Posicao Sortear() => _random.Next(4) switch
    {
        0 => new Posicao(1, 0),
        1 => new Posicao(-1, 0),
        2 => new Posicao(0, 1),
        _ => new Posicao(0, -1)
    };

    private static int Distancia(Posicao a, Posicao b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private void Anotar(string texto)
    {
        Cronica.Enqueue($"[dia {Dia}] {texto}");
        while (Cronica.Count > MaximoDaCronica) Cronica.Dequeue();
    }
}
