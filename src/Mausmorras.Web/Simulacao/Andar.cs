using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

/// <summary>
/// Um andar do mundo. Em vez de cada personagem calcular o próprio caminho (150+ buscas por ciclo),
/// o andar mantém um campo de distâncias por tipo de alvo, compartilhado por todos: andar até o alvo
/// é só descer pro vizinho com distância menor.
/// </summary>
public sealed class Andar
{
    public const int SemCaminho = int.MaxValue;
    private static readonly (int X, int Y)[] Vizinhos = { (0, -1), (0, 1), (1, 0), (-1, 0) };

    private readonly Dictionary<Alvo, int[]> _campos = new();
    private readonly HashSet<Alvo> _vencidos = new(Enum.GetValues<Alvo>());
    private readonly HashSet<Posicao> _monstros = new();
    private readonly HashSet<Posicao> _dragoes = new();

    public MapaDaMasmorra Mapa { get; }
    public Posicao Chegada { get; }
    public Posicao? Escada { get; }
    public int TotalCaminhavel { get; }
    public int TotalExplorado { get; private set; }
    public bool TemDragao => _dragoes.Count > 0;

    public Andar(MapaDaMasmorra mapa, Posicao chegada, Posicao? escada)
    {
        Mapa = mapa;
        Chegada = chegada;
        Escada = escada;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa.EhCaminhavel(x, y)) TotalCaminhavel++;
    }

    public void Revelar(Posicao p, int raio)
    {
        for (var x = p.X - raio; x <= p.X + raio; x++)
            for (var y = p.Y - raio; y <= p.Y + raio; y++)
            {
                if (!Mapa.DentroDosLimites(x, y) || Mapa.FoiExplorada(x, y)) continue;
                Mapa.MarcarExplorada(x, y);
                if (Mapa.EhCaminhavel(x, y)) TotalExplorado++;
            }
    }

    public void MarcarMonstros(IEnumerable<Monstro> monstros)
    {
        _monstros.Clear();
        _dragoes.Clear();
        foreach (var m in monstros)
        {
            _monstros.Add(m.Posicao);
            if (m.Especie == Especie.Dragao) _dragoes.Add(m.Posicao);
        }
        _vencidos.Add(Alvo.Monstro);
        _vencidos.Add(Alvo.Dragao);
    }

    /// <summary>Chamado quando uma obra muda por onde dá pra passar.</summary>
    public void Reconstruir() => _vencidos.UnionWith(Enum.GetValues<Alvo>());

    /// <summary>Chamado de tempos em tempos: só os alvos que mudam sozinhos.</summary>
    public void Renovar() => _vencidos.UnionWith(new[] { Alvo.Fronteira, Alvo.Ouro, Alvo.Comida, Alvo.Madeira, Alvo.Peixe });

    public int Distancia(Alvo alvo, Posicao p) => Campo(alvo)[p.Y * Mapa.Largura + p.X];

    public Posicao? Passo(Alvo alvo, Posicao p, Random random)
    {
        var campo = Campo(alvo);
        var melhor = campo[p.Y * Mapa.Largura + p.X];
        if (melhor == SemCaminho) return null;

        Posicao? escolha = null;
        var inicio = random.Next(4);
        for (var i = 0; i < 4; i++)
        {
            var (dx, dy) = Vizinhos[(inicio + i) % 4];
            var n = new Posicao(p.X + dx, p.Y + dy);
            if (!Mapa.EhCaminhavel(n)) continue;
            var d = campo[n.Y * Mapa.Largura + n.X];
            if (d < melhor) { melhor = d; escolha = n; }
        }
        return escolha;
    }

    private int[] Campo(Alvo alvo)
    {
        if (_campos.TryGetValue(alvo, out var campo) && !_vencidos.Contains(alvo)) return campo;

        int largura = Mapa.Largura, altura = Mapa.Altura;
        campo ??= new int[largura * altura];
        Array.Fill(campo, SemCaminho);
        var fila = new Queue<(int X, int Y)>();

        for (var x = 0; x < largura; x++)
            for (var y = 0; y < altura; y++)
                if (Mapa.EhCaminhavel(x, y) && EhOrigem(alvo, x, y))
                {
                    campo[y * largura + x] = 0;
                    fila.Enqueue((x, y));
                }

        while (fila.TryDequeue(out var a))
        {
            var proxima = campo[a.Y * largura + a.X] + 1;
            foreach (var (dx, dy) in Vizinhos)
            {
                int x = a.X + dx, y = a.Y + dy;
                if (!Mapa.EhCaminhavel(x, y) || campo[y * largura + x] <= proxima) continue;
                campo[y * largura + x] = proxima;
                fila.Enqueue((x, y));
            }
        }

        _campos[alvo] = campo;
        _vencidos.Remove(alvo);
        return campo;
    }

    private bool EhOrigem(Alvo alvo, int x, int y) => alvo switch
    {
        Alvo.Subir => x == Chegada.X && y == Chegada.Y,
        Alvo.Descer => Escada is { } e && x == e.X && y == e.Y,
        Alvo.Fronteira => Mapa.FoiExplorada(x, y) && Vizinhos.Any(v =>
            Mapa.EhCaminhavel(x + v.X, y + v.Y) && !Mapa.FoiExplorada(x + v.X, y + v.Y)),
        Alvo.Ouro => Mapa.FoiExplorada(x, y) && Mapa[x, y] is TipoDeCelula.Ouro or TipoDeCelula.Item or TipoDeCelula.Cristal or TipoDeCelula.Bau,
        Alvo.Comida => AoLadoDe(x, y, TipoDeCelula.ArvoreFrutifera) || AoLadoDe(x, y, TipoDeCelula.Plantacao),
        Alvo.Madeira => AoLadoDe(x, y, TipoDeCelula.Arvore),
        Alvo.Peixe => Mapa[x, y] != TipoDeCelula.Agua && AoLadoDe(x, y, TipoDeCelula.Agua),
        Alvo.Arena => AoLadoDe(x, y, TipoDeCelula.Arena),
        Alvo.Acampamento => Mapa[x, y] == TipoDeCelula.Acampamento,
        Alvo.Monstro => _monstros.Contains(new Posicao(x, y)),
        Alvo.Dragao => _dragoes.Contains(new Posicao(x, y)),
        _ => false
    };

    private bool AoLadoDe(int x, int y, TipoDeCelula tipo) => Vizinhos.Any(v => Mapa[x + v.X, y + v.Y] == tipo);
}
