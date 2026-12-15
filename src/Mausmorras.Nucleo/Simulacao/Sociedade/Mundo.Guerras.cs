using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Uma guerra entre duas vizinhas. Dura alguns dias e o jogador pode interferir.</summary>
public sealed class Guerra
{
    public string A { get; set; } = "";
    public string B { get; set; } = "";
    public long Fim { get; set; }
    /// <summary>Nome da cidade que o jogador apoiou (null = nenhuma).</summary>
    public string? Apoio { get; set; }
}

/// <summary>Uma missão pequena espalhada pelo mapa. Tipo: 0 ruína com enigma, 1 covil de bandidos, 2 caravana a escoltar.</summary>
public sealed class Missao
{
    public int Tipo { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public long Expira { get; set; }
    /// <summary>Ids de quem foi enviado; vazio = ainda esperando quem se interesse.</summary>
    public List<int> Grupo { get; set; } = new();
    public long PrazoDoGrupo { get; set; }
}

/// <summary>Guerras entre cidades vizinhas e missões do mapa.</summary>
public sealed partial class Mundo
{
    private const int PrecoDoApoio = 150, PresenteDaPaz = 200, DiasDeGuerra = 3, DiasDaMissao = 6;

    public Guerra? GuerraAtual { get; private set; }
    public Missao? MissaoAtual { get; private set; }
    public int GuerrasVividas { get; private set; }
    public int MissoesCumpridas { get; private set; }

    public static readonly string[] NomesDasMissoes = { "Ruína com enigma", "Covil de bandidos", "Caravana perdida" };

    private static readonly (string Pergunta, string Certa, string Errada)[] Enigmas =
    {
        ("Na pedra gasta, o enigma: 'Tenho cidades sem casas, rios sem água e estradas sem gente. O que sou?'", "Um mapa", "Um sonho"),
        ("Gravado na ruína: 'Quanto mais você tira de mim, maior eu fico. O que sou?'", "Um buraco", "Um poço seco"),
        ("O guardião de pedra pergunta: 'Sempre à frente de você, nunca se alcança. O que sou?'", "O amanhã", "A sombra"),
    };

    private void AvancarGuerrasEMissoes()
    {
        if (Ciclo % CiclosPorDia == 5) CuidarDiaDeGuerrasEMissoes();
        if (Ciclo % 10 == 0 && MissaoAtual is { Grupo.Count: > 0 }) ConferirGrupoDaMissao();
    }

    private void CuidarDiaDeGuerrasEMissoes()
    {
        if (GuerraAtual is { } g)
        {
            foreach (var n in new[] { g.A, g.B })
                if (Cidades.FirstOrDefault(c => c.Nome == n) is { } c && c.Gente > 10) c.Gente -= 1 + c.Gente / 40;
            if (Ciclo >= g.Fim) EncerrarGuerra();
        }
        else if (Dia >= 6 && DecisaoPendente is null && Cidades.Count(c => c.Gente >= 15) >= 2 && _random.Next(7) == 0) DeclararGuerra();

        if (MissaoAtual is { } m)
        {
            if (Ciclo >= m.Expira && m.Grupo.Count == 0)
            {
                MissaoAtual = null;
                Anotar($"A pista da missão ({NomesDasMissoes[m.Tipo].ToLower()}) esfriou e ninguém foi.");
            }
        }
        else if (Dia >= 4 && _random.Next(3) == 0) OferecerMissao(_random.Next(3));
    }

    // ---------- guerras ----------

    private int Forca(Cidade c) => c.Gente + (c.Aliada ? 6 : 0) + c.Estagio * 4;

    /// <summary>Sorteia duas vizinhas, abre a guerra e propõe a decisão; público para o teste.</summary>
    public void DeclararGuerra()
    {
        var par = Cidades.Where(c => c.Gente >= 12).OrderBy(_ => _random.Next()).Take(2).ToList();
        if (par.Count < 2 || GuerraAtual is not null) return;
        var (a, b) = (par[0], par[1]);
        GuerraAtual = new Guerra { A = a.Nome, B = b.Nome, Fim = Ciclo + DiasDeGuerra * CiclosPorDia };
        GuerrasVividas++;
        Anotar($"!! {a.Nome} e {b.Nome} entram em guerra por terras e pedágios.", Em(0, Centro(a)));
        if (DecisaoPendente is not null) return;
        Propor($"Guerra: {a.Nome} contra {b.Nome}",
            $"As duas vizinhas se atacam e os campos queimam. Um presente de {PresenteDaPaz} de comida pode apaziguar os dois lados. Ficar de fora poupa o cofre, mas refugiados vão bater à porta. Também dá pra apoiar um dos lados ({PrecoDoApoio} de tesouro) no painel.",
            "Apaziguar", "Ficar de fora",
            new PesoDaDecisao(Custa(0, PresenteDaPaz, "a guerra termina em paz", 0), Custa(0, 0, "poupa o cofre", 1, nota: "a guerra segue e refugiados podem chegar")), aceitar => { if (aceitar) Apaziguar(); else Anotar("(você) A vila fica de fora da guerra."); });
    }

    public void Apaziguar()
    {
        if (GuerraAtual is not { } g) return;
        if (Comida < PresenteDaPaz) { Anotar($"(você) Falta comida pra apaziguar: são {PresenteDaPaz}."); return; }
        Comida -= PresenteDaPaz;
        var lados = Cidades.Where(c => c.Nome == g.A || c.Nome == g.B).ToList();
        foreach (var c in lados)
        {
            c.Gente = Math.Min(GenteMaxima, c.Gente + 4);
            if (!c.Aliada && _random.Next(2) == 0) Aliar(c);
        }
        GuerraAtual = null;
        Anotar($"** O presente da vila acalma {g.A} e {g.B}: a guerra termina em paz. **", lados.Count > 0 ? Em(0, Centro(lados[0])) : Praca);
    }

    public void ApoiarNaGuerra(string nome)
    {
        if (GuerraAtual is not { } g || (nome != g.A && nome != g.B)) return;
        if (g.Apoio is not null) { Anotar("(você) A vila já escolheu um lado."); return; }
        if (Tesouro < PrecoDoApoio) { Anotar($"(você) Falta tesouro pro apoio: são {PrecoDoApoio}."); return; }
        Tesouro -= PrecoDoApoio;
        g.Apoio = nome;
        Anotar($"(você) A vila manda armas e soldados em apoio a {nome}.", Cidades.FirstOrDefault(c => c.Nome == nome) is { } c ? Em(0, Centro(c)) : null);
    }

    private void EncerrarGuerra()
    {
        if (GuerraAtual is not { } g) return;
        GuerraAtual = null;
        if (Cidades.FirstOrDefault(c => c.Nome == g.A) is not { } a || Cidades.FirstOrDefault(c => c.Nome == g.B) is not { } b) return;

        Cidade vence, perde;
        if (g.Apoio is not null) (vence, perde) = g.Apoio == a.Nome ? (a, b) : (b, a);
        else (vence, perde) = Forca(a) + _random.Next(-12, 13) >= Forca(b) ? (a, b) : (b, a);

        var baixas = Math.Max(3, perde.Gente * 3 / 10);
        perde.Gente = Math.Max(8, perde.Gente - baixas);
        vence.Gente = Math.Max(8, vence.Gente - vence.Gente / 8);

        if (g.Apoio is not null)
        {
            var tributo = vence.Gente * 3;
            Tesouro += tributo;
            if (!vence.Aliada) Aliar(vence);
            perde.RancorAte = Ciclo + CiclosPorDia * 4;
            perde.Aliada = false;
            Anotar($"** {vence.Nome} vence a guerra com a ajuda da vila e paga {tributo} de tributo. {perde.Nome} perde {baixas} moradores e guarda rancor. **", Em(0, Centro(vence)));
        }
        else
        {
            var refugiados = Math.Max(0, Math.Min(_random.Next(4, 8), LimiteMaximoDePessoas - Habitantes.Count));
            for (var i = 0; i < refugiados; i++) Habitantes.Add(NovoHabitante(crianca: false));
            Anotar($"!! {vence.Nome} vence {perde.Nome}, que perde {baixas} moradores. {refugiados} refugiados chegam à vila.", Em(0, Centro(perde)));
        }
    }

    // ---------- missões ----------

    /// <summary>Marca uma missão num ponto livre do mapa; público para o teste.</summary>
    public bool OferecerMissao(int tipo)
    {
        if (MissaoAtual is not null) return false;
        var mapa = Andares[0].Mapa;
        var praca = Andares[0].Chegada;
        for (var t = 0; t < 400; t++)
        {
            int x = praca.X + _random.Next(-170, 171), y = praca.Y + _random.Next(-110, 111);
            var p = new Posicao(x, y);
            if (!mapa.DentroDosLimites(x, y) || Distancia(p, praca) < 40 || PertoDeCidade(p) || mapa[x, y] is not (TipoDeCelula.Grama or TipoDeCelula.Terra)) continue;
            MissaoAtual = new Missao { Tipo = tipo, X = x, Y = y, Expira = Ciclo + DiasDaMissao * CiclosPorDia };
            var texto = tipo switch
            {
                0 => "Uma ruína antiga com um enigma gravado foi avistada",
                1 => "Bandidos montaram um covil e assaltam a estrada",
                _ => "Uma caravana perdida pede escolta"
            };
            Anotar($"{texto}. Envie um grupo pelo painel de missão.", Em(0, p));
            return true;
        }
        return false;
    }

    /// <summary>Escolhe os melhores adultos da vila e os manda marchando pro local.</summary>
    public void EnviarMissao()
    {
        if (MissaoAtual is not { } m) { Anotar("(você) Não há missão no mapa."); return; }
        if (m.Grupo.Count > 0) { Anotar("(você) O grupo já está a caminho."); return; }
        var candidatos = Habitantes.Where(h => h.Andar == 0 && !h.Crianca && !h.Expedicao && h.Vida > h.VidaMaxima / 2)
            .OrderByDescending(h => h.Oficio == Oficio.Guerreira ? 1 : 0).ThenByDescending(h => h.Nivel + h.Arma + h.Armadura).Take(m.Tipo == 1 ? 8 : 4).ToList();
        if (candidatos.Count < (m.Tipo == 1 ? 4 : 2)) { Anotar("(você) Gente de menos pra mandar."); return; }

        var destino = new Posicao(m.X, m.Y);
        foreach (var h in candidatos)
        {
            var caminho = Andares[0].CaminhoAte(h.Posicao, destino);
            if (caminho.Count == 0) continue;
            Interromper(h);
            foreach (var p in caminho) h.Ordem.Enqueue(p);
            m.Grupo.Add(h.Id);
        }
        if (m.Grupo.Count == 0) { Anotar("(você) Não há caminho até lá."); return; }
        m.PrazoDoGrupo = Ciclo + CiclosPorDia * 3;
        Anotar($"(você) {m.Grupo.Count} pessoas partem para a missão: {NomesDasMissoes[m.Tipo].ToLower()}.", Em(0, destino));
    }

    private void ConferirGrupoDaMissao()
    {
        if (MissaoAtual is not { } m) return;
        var vivos = Habitantes.Where(h => m.Grupo.Contains(h.Id)).ToList();
        var destino = new Posicao(m.X, m.Y);
        if (vivos.Count == 0) { MissaoAtual = null; Anotar("!! O grupo da missão nunca voltou."); return; }
        if (vivos.Any(h => h.Andar == 0 && Distancia(h.Posicao, destino) <= 3))
        {
            if (DecisaoPendente is not null) return; // espera a pergunta atual ser respondida
            ResolverMissao(m, vivos);
        }
        else if (Ciclo >= m.PrazoDoGrupo)
        {
            MissaoAtual = null;
            Anotar("O grupo da missão se perdeu no caminho e voltou de mãos vazias.");
        }
    }

    /// <summary>A ruína pergunta; público só pelo gancho de teste.</summary>
    private void ProporEnigma(List<Habitante> vivos, Lugar? onde)
    {
        var e = Enigmas[_random.Next(Enigmas.Length)];
        var certaPrimeiro = _random.Next(2) == 0;
        Propor("Enigma da ruína", e.Pergunta, certaPrimeiro ? e.Certa : e.Errada, certaPrimeiro ? e.Errada : e.Certa,
        new PesoDaDecisao(Custa(0, 0, "300 a 500 de tesouro se acertar", 1, vidas: true, nota: "errar fere o grupo"), Custa(0, 0, "300 a 500 de tesouro se acertar", 1, vidas: true, nota: "errar fere o grupo")), aceitar =>
        {
            if (aceitar == certaPrimeiro)
            {
                var premio = 300 + _random.Next(0, 200);
                Tesouro += premio;
                foreach (var h in vivos) GanharExperiencia(h, h.Nivel * 2);
                MissoesCumpridas++;
                Anotar($"** O enigma da ruína é decifrado: uma câmara se abre com {premio} de tesouro. **", onde);
            }
            else
            {
                foreach (var h in vivos) Ferir(h, 0.3, "numa armadilha da ruína");
                Anotar("!! Resposta errada: a ruína dispara uma armadilha e o grupo volta ferido.", onde);
            }
        });
    }

    private void ResolverMissao(Missao m, List<Habitante> vivos)
    {
        var onde = Em(0, new Posicao(m.X, m.Y));
        var forca = vivos.Sum(h => h.Nivel + h.Arma + h.Armadura + (h.Oficio == Oficio.Guerreira ? 3 : 0));
        MissaoAtual = null;
        switch (m.Tipo)
        {
            case 0:
                ProporEnigma(vivos, onde);
                break;
            case 1:
                var bandidos = 6 + (int)Dia / 2 + _random.Next(0, 8);
                if (forca + _random.Next(-3, 4) >= bandidos)
                {
                    var saque = 250 + bandidos * 15;
                    Ganhar(Fonte.Saque, saque); Comida += 100;
                    foreach (var h in vivos) GanharExperiencia(h, h.Nivel * 2);
                    MissoesCumpridas++;
                    Anotar($"** O covil de bandidos é destruído: {saque} de tesouro e 100 de comida recuperados. **", onde);
                }
                else
                {
                    foreach (var h in vivos) Ferir(h, 0.6, "num covil de bandidos");
                    Anotar("!! Os bandidos eram mais numerosos: o grupo foge ferido do covil.", onde);
                }
                break;
            default:
                if (_random.Next(100) < 30 && forca < 14)
                {
                    foreach (var h in vivos) Ferir(h, 0.4, "numa emboscada na estrada");
                    Anotar("!! A caravana é emboscada no caminho: o grupo a salva, mas volta ferido, sem pagamento.", onde);
                    break;
                }
                var carga = 150 + vivos.Count * 25;
                Comida += carga; Ganhar(Fonte.Caravanas, carga + 100);
                MissoesCumpridas++;
                Anotar($"** A caravana perdida chega à vila escoltada e paga {carga + 100} de tesouro e {carga} de comida. **", Praca);
                break;
        }
    }

    private void RestaurarGuerras(Guerra? guerra, Missao? missao, int? guerras, int? missoes)
    {
        GuerraAtual = guerra; MissaoAtual = missao;
        GuerrasVividas = guerras ?? 0; MissoesCumpridas = missoes ?? 0;
    }

    /// <summary>Só para o teste: faz a guerra acabar já.</summary>
    public void TerminarGuerraAgora() { if (GuerraAtual is { } g) g.Fim = Ciclo; CuidarDiaDeGuerrasEMissoes(); }

    /// <summary>Só para o teste: dá o chute da chegada ao local e resolve a missão com quem foi enviado.</summary>
    public void ChegarNaMissaoAgora()
    {
        if (MissaoAtual is not { } m) return;
        var vivos = Habitantes.Where(h => m.Grupo.Contains(h.Id)).ToList();
        foreach (var h in vivos) h.Posicao = new Posicao(m.X, m.Y);
        ConferirGrupoDaMissao();
    }
}
