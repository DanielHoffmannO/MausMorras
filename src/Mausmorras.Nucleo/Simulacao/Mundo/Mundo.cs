using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// O mundo inteiro: uma vila na superfície e cavernas embaixo, com uma população que vive sozinha.
/// Está dividido por assunto: geração, rotina dos habitantes, combate, sociedade (construções) e tempo.
/// </summary>
public sealed partial class Mundo
{
    public const int Populacao = 150;
    private const int NivelDeVeterano = 8;
    private const double NiveisPorAmeaca = 12;

    private readonly Random _random;
    private int _proximoId;

    public List<Andar> Andares { get; } = new();
    public List<Habitante> Habitantes { get; } = new();
    public List<List<Monstro>> Monstros { get; } = new();

    public long Ciclo { get; private set; }
    public int Comida { get; private set; } = 600;
    public int Madeira { get; private set; }
    public int Mortes { get; private set; }
    public int Abates { get; private set; }
    public int Nascimentos { get; private set; }

    /// <summary>Identifica este mundo (muda num mundo novo ou ao carregar): o navegador só reaproveita o mapa que guardou se a época for a mesma.</summary>
    public int Epoca { get; } = Random.Shared.Next(1, int.MaxValue);

    public Mundo(int semente) : this(semente, LarguraPadrao, AlturaPadrao) { }

    /// <summary>Só os testes pedem outro tamanho (o mapa antigo, pra provar que o save velho carrega).</summary>
    internal Mundo(int semente, int largura, int altura)
    {
        (LarguraDaVila, AlturaDaVila) = (largura, altura);
        _random = new Random(semente);
        GerarMundo();
        for (var i = 0; i < Populacao; i++) Habitantes.Add(NovoHabitante(crianca: false));
        Anotar($"{Populacao} habitantes fundam a vila.");
    }

    /// <summary>Um ciclo da simulação.</summary>
    public void Avancar()
    {
        Ciclo++;
        var t = System.Diagnostics.Stopwatch.GetTimestamp();
        void Marcar(int fase) { var agora = System.Diagnostics.Stopwatch.GetTimestamp(); Perfil[fase] += agora - t; t = agora; }

        ManterCampos();
        IndexarMonstros(); Marcar(0);
        AvancarTempo(); Marcar(1);
        CuidarDasDecisoes();
        MoverCaravanas(); Marcar(2);
        foreach (var h in Habitantes.ToArray()) Agir(h);
        Marcar(3);
        for (var n = 0; n < Andares.Count; n++) MoverMonstros(n);
        Marcar(4);
        AvancarMagos();
        EnterrarMortos();

        Reabastecer(); Marcar(5);
        Evoluir(); Marcar(6);
        AvancarCaca();
        AvancarPantano();
        AvancarGuerrasEMissoes();
        foreach (var g in MasmorrasDeGigante) AvancarMasmorraDeGigante(g);
        AvancarFogo();
        Marcar(7);
    }

    // índice dos monstros por célula, refeito a cada ciclo: ninguém precisa varrer a lista toda pra achar um vizinho
    private Dictionary<int, Monstro>[]? _celulasDeMonstros;
    private bool _haInvasores;

    internal void IndexarMonstros()
    {
        _celulasDeMonstros ??= Enumerable.Range(0, Andares.Count).Select(_ => new Dictionary<int, Monstro>()).ToArray();
        for (var n = 0; n < Andares.Count; n++)
        {
            var grade = _celulasDeMonstros[n];
            grade.Clear();
            var largura = Andares[n].Mapa.Largura;
            foreach (var m in Monstros[n])
                if (m.Especie != Especie.Unicornio) // ninguém luta com o unicórnio
                for (var dx = 0; dx < m.Lado; dx++)
                    for (var dy = 0; dy < m.Lado; dy++)
                    {
                        int x = m.Posicao.X + dx, y = m.Posicao.Y + dy;
                        if (x >= 0 && y >= 0 && x < largura && y < Andares[n].Mapa.Altura) grade[y * largura + x] = m;
                    }
        }
        _haInvasores = Monstros[0].Any(m => m.Invasor);
    }

    internal Monstro? MonstroAoLado(Habitante h)
    {
        var grade = _celulasDeMonstros![h.Andar];
        var largura = Andares[h.Andar].Mapa.Largura;
        var p = h.Posicao;
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) })
            if (grade.TryGetValue((p.Y + dy) * largura + p.X + dx, out var m) && m.Vida > 0) return m;
        return null;
    }

    /// <summary>Tempo gasto em cada parte do ciclo (campos, tempo, caravanas, gente, monstros, reabastecer, evoluir, resto), em ticks; só serve pra medir.</summary>
    public static readonly long[] Perfil = new long[8];

    // os campos de distância são recalculados de tempos em tempos, um andar por vez, pra diluir o custo
    private void ManterCampos()
    {
        // a superfície grande não refaz os campos de colheita a cada obra (ver Andar.PausaDosCampos)
        var superficie = Andares[0];
        superficie.Agora = Ciclo;
        superficie.PausaDosCampos = superficie.Mapa.Largura * superficie.Mapa.Altura > 300_000 ? 100 : 0;
        // cada andar refaz o mapa de monstros a cada duas voltas: monstros andam pouco e o custo era o maior da simulação
        if (Ciclo / Andares.Count % 2 == 0) MarcarMonstros((int)(Ciclo % Andares.Count));
        if (Ciclo % 4 == 0) Andares[(int)(Ciclo / 4 % Andares.Count)].Renovar();
        if (Ciclo % 100 == 0) AtualizarDescidas();
    }

    // na superfície, os guerreiros só saem atrás de invasores e da caça menor; gigantes e wyverns ficam pras expedições
    // na superfície grande só contam os que estão a menos de 200 células da praça: ninguém caça mais longe, e o campo de distância custava um terço do ciclo
    private void MarcarMonstros(int n) => Andares[n].MarcarMonstros(
        Monstros[n].Where(m => !m.EhChefe && (n > 0 || (m.Invasor || m.Especie is Especie.Lobo or Especie.Ogro) && Distancia(m.Posicao, Andares[0].Chegada) < 200)),
        Monstros[n].Where(m => m.EhChefe).ToList());

    private void EnterrarMortos()
    {
        foreach (var h in Habitantes.Where(h => h.Vida <= 0).ToList())
        {
            DeixarMarca(h);
            Habitantes.Remove(h);
            LamentarMorte(h);
            Mortes++;
            Lembrar(h, ComoMorreu(h));
            if (h.Nivel >= NivelDeVeterano && !h.Crianca) Anotar(Epitafio(h), Em(h));
        }
    }

    private string Epitafio(Habitante h)
    {
        var onde = h.Andar == 0 ? "na vila" : $"na caverna {Andares[h.Andar].Nome}";
        var titulo = h.Titulo is null ? "" : $" {h.Titulo},";
        return $"† {h.NomeCompleto},{titulo} {NomeDoOficio(h)} de nível {h.Nivel}, morreu {ComoMorreu(h)} {onde}.";
    }

    private static string ComoMorreu(Habitante h) => h.Fome >= 100 ? "de fome" : h.Ferimento ?? "em combate";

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
        if (Ciclo % 40 == 20) RepovoarBiomas(tudoDeUmaVez: false);

        if (Ciclo % 3000 == 0 && !Andares[_andarDoDragao].TemDragao)
        {
            NascerMonstro(_andarDoDragao, Especie.Dragao);
            Anotar("!! Um novo dragão desperta nas profundezas.", OndeEstaODragao());
        }
    }

    /// <summary>O andar que um cliente pede (um número fora da lista vale o mais próximo).</summary>
    internal Andar AndarVisivel(int andar) => Andares[Math.Clamp(andar, 0, Andares.Count - 1)];

    private Posicao Sortear() => Lados[_random.Next(Lados.Length)];
}
