using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Um andar do mundo. Em vez de cada personagem calcular o próprio caminho (150+ buscas por ciclo),
/// o andar mantém um campo de distâncias por tipo de alvo, compartilhado por todos: andar até o alvo
/// é só descer pro vizinho com distância menor.
/// </summary>
public sealed class Andar
{
    public const int SemCaminho = int.MaxValue;
    private static readonly (int X, int Y)[] Vizinhos = { (0, -1), (0, 1), (1, 0), (-1, 0) };

    /// <summary>Quanto o cálculo dos campos custou desde que o processo subiu (por alvo): ticks e chamadas. Só serve pra medir.</summary>
    public static readonly long[] TicksPorAlvo = new long[Enum.GetValues<Alvo>().Max(a => (int)a) + 1];
    public static readonly long[] ChamadasPorAlvo = new long[Enum.GetValues<Alvo>().Max(a => (int)a) + 1];

    /// <summary>
    /// Em andares grandes (a superfície) os campos de colheita não são refeitos mais de uma vez a cada tantos ciclos,
    /// por mais que uma obra os invalide: cada refação varre o mapa inteiro, e quem anda segue o campo velho, passo a passo,
    /// já conferindo se a célula do passo é livre. Zero (o padrão) desliga o atraso.
    /// </summary>
    public int PausaDosCampos { get; set; }
    /// <summary>O ciclo do mundo; o mundo atualiza a cada ciclo (a pausa dos campos conta por ele).</summary>
    public long Agora { get; set; }
    private readonly Dictionary<Alvo, long> _calculadoEm = new();
    private static bool Lento(Alvo alvo) => alvo is Alvo.Comida or Alvo.Madeira or Alvo.Peixe or Alvo.Minerio or Alvo.Ouro or Alvo.Pier or Alvo.Arena or Alvo.Descer or Alvo.Tesouro;

    private readonly Dictionary<Alvo, int[]> _campos = new();
    private readonly HashSet<Alvo> _vencidos = new(Enum.GetValues<Alvo>());
    private readonly HashSet<Posicao> _monstros = new();
    private readonly HashSet<Posicao> _chefes = new();
    private readonly HashSet<Posicao> _descidasAtivas = new();
    private readonly HashSet<Posicao> _tesouros = new();

    public int Indice { get; }
    public string Nome { get; }
    /// <summary>0 na vila; 1 pro primeiro andar de uma masmorra, e assim por diante.</summary>
    public int Profundidade { get; }
    /// <summary>De qual masmorra faz parte (-1 na vila).</summary>
    public int Masmorra { get; }
    public MapaDaMasmorra Mapa { get; }
    public Posicao Chegada { get; }

    /// <summary>Andar de cima, e a célula dele onde se reaparece ao subir.</summary>
    public int? Pai { get; set; }
    public Posicao NoPai { get; set; }
    /// <summary>Escadas pra baixo: a célula daqui e o andar que ela leva.</summary>
    public Dictionary<Posicao, int> Descidas { get; } = new();
    /// <summary>As escadas que levam ao covil do dragão.</summary>
    public HashSet<Posicao> Covil { get; } = new();
    public bool NoCaminhoDoCovil { get; set; }
    /// <summary>As escadas que levam à gruta gelada (não vão pro save: refeitas ao carregar).</summary>
    public HashSet<Posicao> Gelo { get; } = new();
    public bool NoCaminhoDoGelo { get; set; }
    /// <summary>As escadas que levam ao vulcão (não vão pro save: refeitas ao carregar).</summary>
    public HashSet<Posicao> Lava { get; } = new();
    public bool NoCaminhoDaLava { get; set; }

    public int TotalCaminhavel { get; }
    public int TotalExplorado { get; private set; }
    public bool TemChefe => _chefes.Count > 0;
    public bool TemDragao { get; private set; }
    public bool Explorado => TotalExplorado >= TotalCaminhavel * 0.9;

    public Andar(int indice, string nome, int profundidade, int masmorra, MapaDaMasmorra mapa, Posicao chegada)
    {
        Indice = indice;
        Nome = nome;
        Profundidade = profundidade;
        Masmorra = masmorra;
        Mapa = mapa;
        Chegada = chegada;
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

    /// <param name="perseguiveis">Os que os guerreiros saem caçando por conta própria.</param>
    /// <param name="chefes">Os que só uma expedição enfrenta.</param>
    public void MarcarMonstros(IEnumerable<Monstro> perseguiveis, IReadOnlyCollection<Monstro> chefes)
    {
        _monstros.Clear();
        _chefes.Clear();
        // o corpo todo é alvo: quem ataca chega a qualquer célula dele
        foreach (var m in perseguiveis) for (var dx = 0; dx < m.Lado; dx++) for (var dy = 0; dy < m.Lado; dy++) _monstros.Add(m.Posicao + new Posicao(dx, dy));
        foreach (var m in chefes) for (var dx = 0; dx < m.Lado; dx++) for (var dy = 0; dy < m.Lado; dy++) _chefes.Add(m.Posicao + new Posicao(dx, dy));
        TemDragao = chefes.Any(m => m.Especie == Especie.Dragao);
        _vencidos.Add(Alvo.Monstro);
        _vencidos.Add(Alvo.Chefe);
    }

    /// <summary>Quais escadas pra baixo atraem os exploradores (as de masmorras ainda por explorar).</summary>
    public void AtivarDescidas(IEnumerable<Posicao> escadas)
    {
        _descidasAtivas.Clear();
        _descidasAtivas.UnionWith(escadas);
        _vencidos.Add(Alvo.Descer);
    }

    /// <summary>Os baús das ruínas dos biomas que ainda estão de pé (atraem quem sai em excursão).</summary>
    public void AtivarTesouros(IEnumerable<Posicao> baus)
    {
        _tesouros.Clear();
        _tesouros.UnionWith(baus);
        _vencidos.Add(Alvo.Tesouro);
        _calculadoEm.Remove(Alvo.Tesouro); // são poucos eventos por dia: o campo se refaz na hora, sem esperar a pausa
    }

    /// <summary>Chamado quando uma obra muda por onde dá pra passar.</summary>
    public void Reconstruir() => _vencidos.UnionWith(Enum.GetValues<Alvo>());

    /// <summary>Chamado de tempos em tempos: só os alvos que mudam sozinhos.</summary>
    public void Renovar()
    {
        _vencidos.Add(Alvo.Fronteira);
        if (_renovacoes % 2 == 0) _vencidos.Add(Alvo.Ouro);
        // árvores, lavouras e peixe mudam devagar: refazer o mapa todo toda vez era o maior gasto da simulação
        if (++_renovacoes % 3 == 0) _vencidos.UnionWith(new[] { Alvo.Comida, Alvo.Madeira, Alvo.Peixe, Alvo.Minerio });
    }

    private int _renovacoes;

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

    /// <summary>Menor caminho até um ponto (ou até a célula livre mais próxima dele); vazio se não houver.</summary>
    public List<Posicao> CaminhoAte(Posicao origem, Posicao destino)
    {
        if (!Mapa.EhCaminhavel(destino))
        {
            var vizinho = Vizinhos.Select(v => new Posicao(destino.X + v.X, destino.Y + v.Y)).FirstOrDefault(Mapa.EhCaminhavel);
            if (vizinho == default) return new List<Posicao>();
            destino = vizinho;
        }

        var veioDe = new Dictionary<Posicao, Posicao> { [origem] = origem };
        var fila = new Queue<Posicao>();
        fila.Enqueue(origem);
        while (fila.TryDequeue(out var atual) && !veioDe.ContainsKey(destino))
            foreach (var (dx, dy) in Vizinhos)
            {
                var n = new Posicao(atual.X + dx, atual.Y + dy);
                if (!Mapa.EhCaminhavel(n) || veioDe.ContainsKey(n)) continue;
                veioDe[n] = atual;
                fila.Enqueue(n);
            }

        var caminho = new List<Posicao>();
        if (!veioDe.ContainsKey(destino)) return caminho;
        for (var p = destino; p != origem; p = veioDe[p]) caminho.Add(p);
        caminho.Reverse();
        return caminho;
    }

    private int[]? _fila;

    private int[] Campo(Alvo alvo)
    {
        if (_campos.TryGetValue(alvo, out var campo) && !_vencidos.Contains(alvo)) return campo;
        // o campo velho serve por um tempo (só os de colheita, só no andar grande)
        if (campo is not null && PausaDosCampos > 0 && Lento(alvo) && _calculadoEm.TryGetValue(alvo, out var quando) && Agora - quando < PausaDosCampos) return campo;
        var inicioDoCalculo = System.Diagnostics.Stopwatch.GetTimestamp();

        int largura = Mapa.Largura, altura = Mapa.Altura;
        campo ??= new int[largura * altura];
        Array.Fill(campo, SemCaminho);
        // cada célula entra no máximo uma vez, então um vetor serve de fila
        var fila = _fila ??= new int[largura * altura];
        var fim = 0;

        void Origem(int x, int y)
        {
            if (!Mapa.EhCaminhavel(x, y) || campo[y * largura + x] == 0) return;
            campo[y * largura + x] = 0;
            fila[fim++] = y * largura + x;
        }

        // quando já se sabe onde estão os alvos, não precisa varrer o mapa atrás deles
        IEnumerable<Posicao>? conhecidos = alvo switch
        {
            Alvo.Monstro => _monstros,
            Alvo.Chefe => _chefes,
            Alvo.Covil => Covil,
            Alvo.Gelo => Gelo,
            Alvo.Lava => Lava,
            Alvo.Tesouro => _tesouros,
            Alvo.Descer => _descidasAtivas.Count > 0 ? _descidasAtivas : Descidas.Keys,
            _ => null
        };
        if (conhecidos is not null)
            foreach (var p in conhecidos) Origem(p.X, p.Y);
        else if (alvo == Alvo.Subir) Origem(Chegada.X, Chegada.Y);
        else if (alvo == Alvo.Fronteira && Indice == 0) { } // a superfície nasce toda explorada: nunca há fronteira
        else if (VarrerRapido(alvo, Origem)) { }
        else
            for (var y = 0; y < altura; y++)
                for (var x = 0; x < largura; x++)
                    if (Mapa.EhCaminhavel(x, y) && EhOrigem(alvo, x, y)) Origem(x, y);

        // só vale calcular até onde alguém vai usar: a caça (o faro de quem caça) e o desvio por tesouro
        var limite = alvo switch { Alvo.Monstro => Indice == 0 ? 90 : 35, Alvo.Ouro => 40, _ => SemCaminho };
        // a busca anda direto pelos vetores, sem passar pelo mapa célula a célula (é o maior gasto da simulação)
        var livre = Mapa.Passavel;
        for (var inicio = 0; inicio < fim; inicio++)
        {
            var a = fila[inicio];
            var proxima = campo[a] + 1;
            if (proxima > limite) break;
            int ax = a % largura, ay = a / largura, n;
            if (ax > 0 && livre[n = a - 1] != 0 && campo[n] > proxima) { campo[n] = proxima; fila[fim++] = n; }
            if (ax < largura - 1 && livre[n = a + 1] != 0 && campo[n] > proxima) { campo[n] = proxima; fila[fim++] = n; }
            if (ay > 0 && livre[n = a - largura] != 0 && campo[n] > proxima) { campo[n] = proxima; fila[fim++] = n; }
            if (ay < altura - 1 && livre[n = a + largura] != 0 && campo[n] > proxima) { campo[n] = proxima; fila[fim++] = n; }
        }

        _campos[alvo] = campo;
        _calculadoEm[alvo] = Agora;
        _vencidos.Remove(alvo);
        TicksPorAlvo[(int)alvo] += System.Diagnostics.Stopwatch.GetTimestamp() - inicioDoCalculo;
        ChamadasPorAlvo[(int)alvo]++;
        return campo;
    }

    /// <summary>
    /// Acha as origens de alvos "ao lado de um tipo de célula" direto no vetor, sem o indexador (o mapa grande tem 700 mil células).
    /// Devolve falso se o alvo não é desse tipo e precisa da varredura lenta.
    /// </summary>
    private bool VarrerRapido(Alvo alvo, Action<int, int> origem)
    {
        var vizinhoE = new bool[256];
        bool proprio = false, naoAgua = false;
        void Marcar(params TipoDeCelula[] tipos) { foreach (var t in tipos) vizinhoE[(int)t] = true; }
        switch (alvo)
        {
            case Alvo.Comida: Marcar(TipoDeCelula.ArvoreFrutifera, TipoDeCelula.Plantacao); break;
            case Alvo.Madeira: Marcar(TipoDeCelula.Arvore); break;
            case Alvo.Peixe: Marcar(TipoDeCelula.Agua, TipoDeCelula.Brejo); naoAgua = true; break;
            case Alvo.Arena: Marcar(TipoDeCelula.Arena); break;
            case Alvo.Minerio: Marcar(TipoDeCelula.Mina); break;
            case Alvo.Pier: Marcar(TipoDeCelula.Pier); proprio = true; break;
            default: return false;
        }

        int largura = Mapa.Largura, altura = Mapa.Altura;
        var celulas = Mapa.Celulas;
        var livre = Mapa.Passavel;
        for (var y = 1; y < altura - 1; y++)
        {
            var linha = y * largura;
            for (var x = 1; x < largura - 1; x++)
            {
                var i = linha + x;
                if (livre[i] == 0) continue;
                if (proprio) { if (vizinhoE[(int)celulas[i]]) origem(x, y); continue; }
                if (naoAgua && celulas[i] == TipoDeCelula.Agua) continue;
                if (vizinhoE[(int)celulas[i - 1]] || vizinhoE[(int)celulas[i + 1]] || vizinhoE[(int)celulas[i - largura]] || vizinhoE[(int)celulas[i + largura]]) origem(x, y);
            }
        }
        return true;
    }

    private bool EhOrigem(Alvo alvo, int x, int y) => alvo switch
    {
        Alvo.Descer => _descidasAtivas.Count > 0 ? _descidasAtivas.Contains(new Posicao(x, y)) : Descidas.ContainsKey(new Posicao(x, y)),
        Alvo.Fronteira => Mapa.FoiExplorada(x, y) && NaBorda(x, y),
        Alvo.Ouro => Mapa.FoiExplorada(x, y) && Mapa[x, y] is TipoDeCelula.Ouro or TipoDeCelula.Item or TipoDeCelula.Cristal or TipoDeCelula.Bau,
        Alvo.Comida => AoLadoDe(x, y, TipoDeCelula.ArvoreFrutifera) || AoLadoDe(x, y, TipoDeCelula.Plantacao),
        Alvo.Madeira => AoLadoDe(x, y, TipoDeCelula.Arvore),
        Alvo.Peixe => Mapa[x, y] != TipoDeCelula.Agua && (AoLadoDe(x, y, TipoDeCelula.Agua) || AoLadoDe(x, y, TipoDeCelula.Brejo)),
        Alvo.Arena => AoLadoDe(x, y, TipoDeCelula.Arena),
        Alvo.Minerio => AoLadoDe(x, y, TipoDeCelula.Mina),
        Alvo.Acampamento => Mapa[x, y] == TipoDeCelula.Acampamento,
        Alvo.Pier => Mapa[x, y] == TipoDeCelula.Pier,
        _ => false
    };

    private bool NaBorda(int x, int y)
    {
        foreach (var (dx, dy) in Vizinhos)
            if (Mapa.EhCaminhavel(x + dx, y + dy) && !Mapa.FoiExplorada(x + dx, y + dy)) return true;
        return false;
    }

    private bool AoLadoDe(int x, int y, TipoDeCelula tipo)
    {
        foreach (var (dx, dy) in Vizinhos)
            if (Mapa[x + dx, y + dy] == tipo) return true;
        return false;
    }
}
