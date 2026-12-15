using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Luta dinâmica: além de trocar golpes, quem luta avança contra o inimigo, parte pra cima numa investida (dois passos e um
/// golpe mais forte), desvia dos golpes (mais quem é leve), empurra o inimigo (pra lava, fogo, água ou parede, que machucam
/// mais) e recua quando a vida está baixa. Chefes grandes não são empurrados. Nada disso vai pro save: é só jeito de lutar.
/// </summary>
public sealed partial class Mundo
{
    /// <summary>Um clarão ou seta curta no mapa; some em poucos ciclos e não vai pro save.</summary>
    public sealed record Efeito(int Id, int Andar, int X, int Y, int Tipo, int Dx, int Dy, long Ate);

    public const int EfeitoEmpurrao = 0, EfeitoInvestida = 1, EfeitoEsquiva = 2, EfeitoChama = 3, EfeitoBatida = 4, EfeitoRecuo = 5;
    private const int CiclosDeEfeito = 12, MaximoDeEfeitos = 60, PausaDaInvestida = 10;

    private readonly List<Efeito> _efeitos = new();
    private int _proximoEfeito;
    private long _ultimaNotaDeLuta = -100000;

    public IReadOnlyList<Efeito> Efeitos => _efeitos;

    /// <summary>Desligar volta à luta antiga (só troca de golpes); serve pra comparar o equilíbrio nos testes.</summary>
    internal bool LutaDinamica { get; set; } = true;

    // contadores só da memória: os testes e o painel de curiosidades olham
    public int Investidas { get; private set; }
    public int Esquivas { get; private set; }
    public int Empurroes { get; private set; }
    public int EmpurroesNoPerigo { get; private set; }
    public int Recuos { get; private set; }
    public int Avancos { get; private set; }

    private static bool Perigosa(TipoDeCelula c) => c is TipoDeCelula.Lava or TipoDeCelula.Fogo or TipoDeCelula.Agua or TipoDeCelula.Armadilha;
    private static bool Ardente(TipoDeCelula c) => c is TipoDeCelula.Lava or TipoDeCelula.Fogo;
    private static bool ImuneAoFogo(Especie e) => e is Especie.Salamandra or Especie.Diabrete or Especie.Golem or Especie.Tita or Especie.Dragao or Especie.Wyvern;

    private void Brilhar(int andar, Posicao p, int tipo, int dx = 0, int dy = 0)
    {
        if (_efeitos.Count > 0 && _efeitos[0].Ate < Ciclo) _efeitos.RemoveAll(e => e.Ate < Ciclo);
        if (_efeitos.Count >= MaximoDeEfeitos) _efeitos.RemoveAt(0);
        _efeitos.Add(new Efeito(++_proximoEfeito, andar, p.X, p.Y, tipo, dx, dy, Ciclo + CiclosDeEfeito));
    }

    private bool HaMonstroEm(int n, Posicao p) =>
        _celulasDeMonstros is { } grade && grade[n].ContainsKey(p.Y * Andares[n].Mapa.Largura + p.X);

    /// <summary>Dá pra pisar sem se machucar e sem esbarrar noutro monstro?</summary>
    private bool CelulaLivre(int n, Posicao p)
    {
        var mapa = Andares[n].Mapa;
        return mapa.EhCaminhavel(p) && !Perigosa(mapa[p.X, p.Y]) && !HaMonstroEm(n, p);
    }

    private void MoverNaGrade(Monstro m, int n, Posicao destino)
    {
        if (_celulasDeMonstros is { } grade)
        {
            var largura = Andares[n].Mapa.Largura;
            var velha = m.Posicao.Y * largura + m.Posicao.X;
            if (grade[n].TryGetValue(velha, out var quem) && quem == m) grade[n].Remove(velha);
            grade[n][destino.Y * largura + destino.X] = m;
        }
        m.Posicao = destino;
    }

    /// <summary>Só para os testes: um turno de luta, com as manobras.</summary>
    internal void ForcarLutaParaTeste(Habitante h, Monstro m) => Lutar(h, m);

    // --- o turno de quem está colado no inimigo -----------------------------------------------

    /// <summary>Devolve se a pessoa gastou o turno numa manobra (recuar ou empurrar) em vez do golpe simples.</summary>
    private bool ManobrarNaLuta(Habitante h, Monstro m)
    {
        if (h.Crianca) return false;
        if (h.Vida < h.VidaMaxima * 0.3 && m.Vida > 10 && _random.Next(100) < 50 && Recuar(h, m)) return true;
        if (m.EhChefe) return false;

        // empurra de preferência quando há perigo logo atrás do inimigo
        var chance = h.Oficio == Oficio.Guerreira ? 9 : 4;
        var atras = PerigoAtras(h, m);
        if (atras == TipoDeCelula.Parede) chance = 18;
        else if (atras == TipoDeCelula.Agua) chance = 15;
        else if (Ardente(atras) && !ImuneAoFogo(m.Especie)) chance = 55;
        return _random.Next(100) < chance && Empurrar(h, m);
    }

    private Posicao DirecaoDe(Habitante h, Monstro m)
    {
        int dx = Math.Sign(m.Posicao.X - h.Posicao.X), dy = Math.Sign(m.Posicao.Y - h.Posicao.Y);
        if (dx == 0 && dy == 0) return Sortear();
        return dx != 0 ? new Posicao(dx, 0) : new Posicao(0, dy);
    }

    /// <summary>O que há nas duas casas atrás do inimigo (o primeiro perigo; Chao quando não há nada).</summary>
    private TipoDeCelula PerigoAtras(Habitante h, Monstro m)
    {
        var mapa = Andares[h.Andar].Mapa;
        var dir = DirecaoDe(h, m);
        var p = m.Posicao;
        for (var i = 0; i < 2; i++)
        {
            p += dir;
            if (!mapa.EhCaminhavel(p)) return TipoDeCelula.Parede;
            if (Perigosa(mapa[p.X, p.Y])) return mapa[p.X, p.Y];
        }
        return TipoDeCelula.Chao;
    }

    /// <summary>Joga o inimigo uma ou duas casas pra trás. Lava e fogo queimam (menos quem é de fogo), água e parede machucam. Chefes não saem do lugar.</summary>
    internal bool Empurrar(Habitante h, Monstro m)
    {
        if (m.EhChefe) return false;
        var n = h.Andar;
        var andar = Andares[n];
        var dir = DirecaoDe(h, m);
        var origem = m.Posicao;
        var destino = origem;
        var bateu = false;
        var passos = _random.Next(1, 3);
        for (var i = 0; i < passos; i++)
        {
            var proximo = destino + dir;
            if (!andar.Mapa.EhCaminhavel(proximo) || HaMonstroEm(n, proximo) || n > 0 && proximo == andar.Chegada) { bateu = true; break; }
            destino = proximo;
            if (Perigosa(andar.Mapa[destino.X, destino.Y])) break;
        }
        if (destino != origem) MoverNaGrade(m, n, destino);

        Empurroes++;
        var golpe = CalcularGolpe(h);
        var dano = Math.Max(1, golpe * 60 / 100);
        var onde = andar.Mapa[destino.X, destino.Y];
        var noFogo = Ardente(onde) && !ImuneAoFogo(m.Especie);
        if (noFogo) { dano += golpe * 2; EmpurroesNoPerigo++; }
        else if (onde == TipoDeCelula.Agua) dano += golpe / 2;
        if (bateu) dano += golpe / 2;

        h.Acao = $"empurrando {m.Nome}";
        if (noFogo) Brilhar(n, destino, EfeitoChama);
        else if (bateu) Brilhar(n, destino + dir, EfeitoBatida);
        else Brilhar(n, destino, EfeitoEmpurrao, dir.X, dir.Y);

        var morreu = Ferir(h, m, dano);
        // só os feitos grandes vão pra crônica: inimigo caído na lava ou no fogo, de tempos em tempos
        if (noFogo && (morreu || Ciclo - _ultimaNotaDeLuta > 150))
        {
            _ultimaNotaDeLuta = Ciclo;
            var lugar = onde == TipoDeCelula.Lava ? "na lava" : "no fogo";
            Anotar($"{h.NomeCompleto} empurra {m.Nome} {lugar}{(morreu ? " e acaba com ele" : "")}!", Em(n, destino));
        }
        return true;
    }

    /// <summary>Quem está com a vida baixa dá um passo pra longe do inimigo, e a rotina o manda pra casa.</summary>
    private bool Recuar(Habitante h, Monstro m)
    {
        var atual = Distancia(h.Posicao, m.Posicao);
        Posicao? melhor = null;
        var distancia = atual;
        foreach (var l in Lados)
        {
            var p = h.Posicao + l;
            var d = Distancia(p, m.Posicao);
            if (d > distancia && CelulaLivre(h.Andar, p)) { melhor = p; distancia = d; }
        }
        if (melhor is not { } destino) return false;

        Brilhar(h.Andar, h.Posicao, EfeitoRecuo, destino.X - h.Posicao.X, destino.Y - h.Posicao.Y);
        h.Posicao = destino;
        h.Voltando = true;
        h.Acao = "recuando ferida";
        Recuos++;
        return true;
    }

    // --- o desvio de quem apanha --------------------------------------------------------------

    /// <summary>Gente leve desvia mais; armadura pesa. Quem desvia não leva o golpe e sai do lugar.</summary>
    internal bool TentarEsquivar(Monstro m, Habitante h)
    {
        if (!LutaDinamica) return false;
        var chance = h.Crianca ? 10
            : h.Oficio == Oficio.Guerreira ? Math.Max(3, 7 - h.Armadura / 2)
            : Math.Max(5, 18 - h.Armadura * 2);
        if (m.EhChefe) chance /= 2;
        if (_random.Next(100) >= chance) return false;

        var vagas = Lados.Select(l => h.Posicao + l).Where(p => CelulaLivre(h.Andar, p)).ToList();
        if (vagas.Count == 0) return false;
        var destino = vagas[_random.Next(vagas.Count)];
        Brilhar(h.Andar, h.Posicao, EfeitoEsquiva);
        h.Posicao = destino;
        h.Acao = "esquivando";
        Esquivas++;
        return true;
    }

    // --- aproximar e investir -----------------------------------------------------------------

    private static bool VaiAoEncontro(Habitante h, Monstro m, int andar) =>
        m.Vida > 0 && (m.EhChefe ? h.Expedicao : andar > 0 || m.Invasor || m.Especie is Especie.Lobo or Especie.Ogro);

    /// <summary>
    /// A guerreira com saúde não espera o inimigo chegar: a poucos passos, avança contra ele; em linha reta e a duas ou três casas,
    /// parte numa investida (dois passos e um golpe mais forte, com pausa). Devolve se usou o turno.
    /// </summary>
    internal bool AvancarNaLuta(Habitante h, Andar andar)
    {
        var lista = Monstros[h.Andar];
        if (lista.Count == 0 || h.Vida < h.VidaMaxima * 0.6) return false;
        if (h.Expedicao && h.Andar != h.AndarDaExpedicao) return false;
        if (h.Andar > 0 && andar.Profundidade <= 2 && _haInvasores && !h.Expedicao) return false;

        Monstro? alvo = null;
        var melhor = 7;
        foreach (var m in lista)
        {
            if (m.Especie == Especie.Unicornio) continue;
            var d = Distancia(m.Posicao, h.Posicao);
            if (d < 2 || d >= melhor || !VaiAoEncontro(h, m, h.Andar)) continue;
            melhor = d;
            alvo = m;
        }
        if (alvo is null) return false;

        int dx = alvo.Posicao.X - h.Posicao.X, dy = alvo.Posicao.Y - h.Posicao.Y;
        if ((dx == 0 || dy == 0) && melhor <= 3 && h.Recarga <= Ciclo)
        {
            var dir = new Posicao(Math.Sign(dx), Math.Sign(dy));
            var passos = melhor - 1;
            var p = h.Posicao;
            var livre = true;
            for (var i = 0; i < passos && livre; i++) { p += dir; livre = CelulaLivre(h.Andar, p); }
            if (livre)
            {
                Brilhar(h.Andar, p, EfeitoInvestida, dir.X, dir.Y);
                h.Posicao = p;
                if (h.Andar > 0) andar.Revelar(p, 4);
                h.Recarga = Ciclo + PausaDaInvestida;
                h.Acao = $"investindo contra {alvo.Nome}";
                Investidas++;
                Ferir(h, alvo, CalcularGolpe(h) * 14 / 10);
                return true;
            }
        }

        // senão um passo na direção dele, só se o caminho real (o campo de distância) também encurta
        var campo = alvo.EhChefe ? Alvo.Chefe : Alvo.Monstro;
        var atual = andar.Distancia(campo, h.Posicao);
        if (atual == Andar.SemCaminho || atual <= 1) return false;
        Posicao? passo = null;
        var menor = atual;
        foreach (var l in Lados)
        {
            var p = h.Posicao + l;
            if (!andar.Mapa.EhCaminhavel(p) || !CelulaLivre(h.Andar, p)) continue;
            var d = andar.Distancia(campo, p);
            if (d < menor) { menor = d; passo = p; }
        }
        if (passo is not { } destino) return false;
        h.Posicao = destino;
        if (h.Andar > 0) andar.Revelar(destino, 4);
        h.Acao = $"avançando contra {alvo.Nome}";
        Avancos++;
        return true;
    }
}
