using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Um bando de lobos: um alfa e de 2 a 5 seguidores. Vive só na memória (o save não guarda; é refeito ao carregar).</summary>
public sealed class Bando
{
    public required Monstro Alfa { get; set; }
    public List<Monstro> Membros { get; } = new();
    public Habitante? Alvo { get; set; }
    public long AlvoVisto { get; set; }
    public long UivoEm { get; set; } = -1000;
    public bool Avisado { get; set; }
}

/// <summary>Lobos andam em bando: seguem o alfa, cercam a presa, uivam e fogem quando o alfa cai; lobo sozinho é raro e covarde.</summary>
public sealed partial class Mundo
{
    private const int MaximoDoBando = 6;
    private readonly List<Bando> _bandos = new();
    private bool _bandosPreparados;
    private long _ultimoAvisoDeBando = -10000;

    public IReadOnlyList<Bando> Bandos => _bandos;

    private Bando FormarBando(List<Monstro> lobos)
    {
        var alfa = lobos.OrderByDescending(l => l.Vida).First();
        var b = new Bando { Alfa = alfa };
        foreach (var l in lobos) { l.Bando = b; l.Foge = 0; b.Membros.Add(l); }
        _bandos.Add(b);
        return b;
    }

    /// <summary>Depois de carregar um save (ou na primeira volta) os lobos soltos perto uns dos outros se juntam em bandos.</summary>
    private void RecomporBandos()
    {
        var soltos = Monstros[0].Where(m => m.Especie == Especie.Lobo && m.Bando is null).ToList();
        foreach (var l in soltos)
        {
            if (l.Bando is not null) continue;
            var perto = soltos.Where(o => o.Bando is null && Distancia(o.Posicao, l.Posicao) <= 8).Take(MaximoDoBando).ToList();
            if (perto.Count >= 3) FormarBando(perto);
        }
    }

    private void ManterBandos()
    {
        if (!_bandosPreparados) { _bandosPreparados = true; RecomporBandos(); }
        for (var i = _bandos.Count - 1; i >= 0; i--)
        {
            var b = _bandos[i];
            b.Membros.RemoveAll(m => m.Vida <= 0);
            if (b.Alfa.Vida <= 0)
            {
                // o alfa caiu: metade dos bandos foge pro mato, a outra metade se dispersa
                var foge = _random.Next(2) == 0;
                foreach (var m in b.Membros) { m.Bando = null; m.Alerta = 0; if (foge) m.Foge = 60; }
                b.Membros.Clear();
                _bandos.RemoveAt(i);
                continue;
            }
            if (b.Membros.Count < 3) // sobrou pouco: o bando se desfaz
            {
                foreach (var m in b.Membros) m.Bando = null;
                b.Membros.Clear();
                _bandos.RemoveAt(i);
                continue;
            }
            if (b.Alvo is { } alvo && (alvo.Vida <= 0 || Ciclo - b.AlvoVisto > 30)) b.Alvo = null;

            var d = Distancia(b.Alfa.Posicao, Andares[0].Chegada);
            if (d > 120) b.Avisado = false;
            else if (d < 75 && !b.Avisado && Ciclo - _ultimoAvisoDeBando > 400)
            {
                b.Avisado = true;
                _ultimoAvisoDeBando = Ciclo;
                Anotar($"Um bando de {b.Membros.Count} lobos, com o alfa à frente, ronda a mata perto da vila.", Em(0, b.Alfa.Posicao));
            }
        }
    }

    private void Uivar(Bando b)
    {
        b.UivoEm = Ciclo;
        foreach (var m in b.Membros) m.Alerta = 20;
        // lobos soltos que ouvem o uivo se juntam ao bando
        foreach (var l in Monstros[0])
            if (b.Membros.Count < MaximoDoBando && l.Especie == Especie.Lobo && l.Bando is null && l.Foge == 0 && Distancia(l.Posicao, b.Alfa.Posicao) <= 16)
            {
                l.Bando = b; l.Alerta = 20; b.Membros.Add(l);
            }
    }

    /// <summary>Devolve verdadeiro quando o lobo já fez o que tinha de fazer neste ciclo.</summary>
    private bool ComportarLobo(Monstro m, Habitante? presa, int distancia, Andar andar, Dictionary<int, List<Habitante>> blocos)
    {
        var b = m.Bando;
        if (m.Alerta > 0) m.Alerta--;

        if (m.Foge > 0)
        {
            m.Foge--;
            if (_random.Next(3) != 0) Afastar(m, distancia <= 16 ? presa : null, andar);
            return true;
        }

        if (b is null)
        {
            // sozinho, o lobo foge de qualquer grupo
            if (presa is null || distancia > 8) return false;
            var gente = 0;
            int bx = m.Posicao.X >> 5, by = m.Posicao.Y >> 5;
            for (var j = by - 1; j <= by + 1; j++)
                for (var i = bx - 1; i <= bx + 1; i++)
                    if (blocos.TryGetValue(j * 4096 + i, out var vizinhos))
                        foreach (var h in vizinhos) if (Distancia(h.Posicao, m.Posicao) <= 8) gente++;
            if (gente < 3) return false;
            if (_random.Next(4) != 0) Afastar(m, presa, andar);
            return true;
        }

        if (distancia <= 1)
        {
            if (_random.Next(2) == 0 && !TentarEsquivar(m, presa!))
            {
                presa!.Vida -= DanoNoHabitante(m, presa);
                presa.Ferimento = $"nas garras de {m.Nome}";
            }
            return true;
        }

        var alvo = presa is not null && distancia <= m.Faro ? presa : m.Alerta > 0 ? b.Alvo : null;
        if (m.EhAlfa)
        {
            if (alvo is not null)
            {
                b.Alvo = alvo; b.AlvoVisto = Ciclo;
                if (Ciclo - b.UivoEm > 150) Uivar(b);
            }
            return false; // o alfa segue o caminho normal: persegue a presa ou vaga
        }
        if (m.Alerta == 0 && _random.Next(3) == 0) return true;

        if (alvo is not null)
        {
            // cerca pelos lados: cada lobo toma um flanco diferente da presa
            var flanco = alvo.Posicao + Lados[b.Membros.IndexOf(m) % 4];
            if (m.Posicao == flanco || !andar.Mapa.EhCaminhavel(flanco)) flanco = alvo.Posicao;
            Andar1(m, flanco, andar, restrito: false);
            return true;
        }

        var alfa = b.Alfa.Posicao;
        if (Distancia(m.Posicao, alfa) > 3) Andar1(m, alfa, andar, restrito: true);
        else if (_random.Next(2) == 0)
        {
            var d = m.Posicao + Sortear();
            if (Distancia(d, alfa) <= 5 && andar.Mapa.EhCaminhavel(d) && !PerigoDaVila(d)) m.Posicao = d;
        }
        return true;
    }

    private bool PerigoDaVila(Posicao d) => Distancia(d, Andares[0].Chegada) < 42 || PertoDeCidade(d);

    /// <summary>Um passo em direção a <paramref name="ate"/>, tentando o outro eixo se o primeiro estiver fechado.</summary>
    private void Andar1(Monstro m, Posicao ate, Andar andar, bool restrito)
    {
        int dx = Math.Sign(ate.X - m.Posicao.X), dy = Math.Sign(ate.Y - m.Posicao.Y);
        var primeiro = dx != 0 && (dy == 0 || Distancia(ate, m.Posicao) % 2 == 0) ? new Posicao(dx, 0) : new Posicao(0, dy);
        var segundo = primeiro.X == 0 ? new Posicao(dx, 0) : new Posicao(0, dy);
        foreach (var passo in new[] { primeiro, segundo })
        {
            if (passo == default) continue;
            var d = m.Posicao + passo;
            if (!andar.Mapa.EhCaminhavel(d) || (restrito && PerigoDaVila(d))) continue;
            m.Posicao = d;
            return;
        }
    }

    private void Afastar(Monstro m, Habitante? de, Andar andar)
    {
        Posicao[] opcoes;
        if (de is not null)
        {
            int dx = -Math.Sign(de.Posicao.X - m.Posicao.X), dy = -Math.Sign(de.Posicao.Y - m.Posicao.Y);
            opcoes = new[] { new Posicao(dx, 0), new Posicao(0, dy), Sortear() };
        }
        else opcoes = new[] { Sortear() };
        foreach (var passo in opcoes)
        {
            if (passo == default) continue;
            var d = m.Posicao + passo;
            if (andar.Mapa.EhCaminhavel(d) && !PerigoDaVila(d)) { m.Posicao = d; return; }
        }
    }

    /// <summary>A mata fora da vila ganha lobos em bando (de 3 a 6); um lobo solitário só aparece de vez em quando.</summary>
    private void RepovoarLobos(int faltam, int longe, bool tudoDeUmaVez)
    {
        var vila = Andares[0];
        while (faltam > 0)
        {
            var tamanho = faltam >= 3 ? Math.Min(faltam, _random.Next(3, MaximoDoBando + 1)) : 1;
            if (tamanho == 1 && (tudoDeUmaVez || _random.Next(6) != 0)) return;
            Posicao? centro = null;
            for (var tentativa = 0; tentativa < 100 && centro is null; tentativa++)
            {
                var p = new Posicao(_random.Next(4, vila.Mapa.Largura - 4), _random.Next(4, vila.Mapa.Altura - 4));
                if (vila.Mapa.EhCaminhavel(p) && Distancia(p, vila.Chegada) >= longe && !PertoDeCidade(p)) centro = p;
            }
            if (centro is not { } c) return;
            var bando = new List<Monstro>();
            for (var i = 0; i < tamanho; i++)
            {
                var p = c;
                for (var t = 0; t < 12 && i > 0; t++)
                {
                    var q = c + new Posicao(_random.Next(-3, 4), _random.Next(-3, 4));
                    if (vila.Mapa.EhCaminhavel(q) && !PertoDeCidade(q)) { p = q; break; }
                }
                var lobo = Monstro.Criar(Especie.Lobo, p, Ameaca);
                Monstros[0].Add(lobo);
                bando.Add(lobo);
            }
            if (bando.Count >= 3) FormarBando(bando);
            faltam -= tamanho;
            // depois da carga inicial, um bando por vez
            if (!tudoDeUmaVez) return;
        }
    }
}
