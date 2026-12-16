namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Bardos e escritores: a vila canta os feitos dos seus heróis e guarda a história deles em livros.</summary>
public sealed partial class Mundo
{
    private const int NivelMinimoDoFeito = 5, FeitosPorHeroi = 8, MaximoDeBaladasPorDia = 3, LivrosPorPrestigio = 3, MaximoDePrestigio = 5;
    private const double PorcaoDeBardos = 0.025, PorcaoDeEscritores = 0.015;

    // sorteio próprio, pra não mexer na sequência de sorte do resto do mundo
    private readonly Random _sorteioLetras = new(131);
    private readonly Dictionary<int, List<string>> _feitos = new();
    private readonly HashSet<int> _livrosDe = new();
    // o que cada herói tinha da última vez que olhamos (chefes, nível); não vai pro save
    private readonly Dictionary<int, (int Chefes, int Nivel)> _vistos = new();
    private int _invasoesVistas = -1;
    private int _baladasHoje;

    public int Livros { get; private set; }
    public int Baladas { get; private set; }
    public int Cantigas { get; private set; }

    /// <summary>Cada três livros dão um degrau de prestígio (até cinco).</summary>
    public int Prestigio => Math.Min(MaximoDePrestigio, Livros / LivrosPorPrestigio);

    public IReadOnlyList<string> FeitosDe(int id) => _feitos.TryGetValue(id, out var l) ? l : Array.Empty<string>();

    // ---- o dia a dia: chamado a cada ciclo, só age no seu momento ----

    private void CuidarDasLetras()
    {
        if (Ciclo % 20 == 0) CantarParaAVila();
        if (Ciclo % 30 == 0) AcompanharOsFeitos();
        if (Ciclo % CiclosPorDia == 250) EscreverOsLivros();
        if (Ciclo % CiclosPorDia == 0) FecharODiaDasLetras();
    }

    /// <summary>Bardo e escritor só trabalham na vila: quem está numa caverna sobe.</summary>
    private bool SubirSeEmCaverna(Habitante h, Andar andar)
    {
        if (h.Andar == 0) return false;
        h.Acao = "voltando pra vila"; Subir(h, andar);
        return true;
    }

    // ---- bardos ----

    private void Cantar(Habitante h, Andar andar)
    {
        if (SubirSeEmCaverna(h, andar)) return;
        if (Distancia(h.Posicao, andar.Chegada) > 6)
        {
            h.Acao = "indo cantar na praça";
            if (!Caminhar(h, andar, Alvo.Subir)) Passear(h, andar);
            return;
        }
        h.Acao = TemTaverna ? "cantando na taverna" : "cantando na praça";
    }

    /// <summary>Quem está perto de um bardo cantando come melhor (menos fome) e se anima (um pouco de vida). Cada um ganha uma vez por vez.</summary>
    private void CantarParaAVila()
    {
        HashSet<int>? servidos = null;
        foreach (var b in Habitantes)
        {
            if (b.Oficio != Oficio.Bardo || b.Andar != 0 || b.Vida <= 0 || !b.Acao.StartsWith("cantando")) continue;
            Cantigas++;
            servidos ??= new HashSet<int>();
            foreach (var h in Habitantes)
            {
                if (h.Id == b.Id || h.Andar != 0 || h.Vida <= 0 || Distancia(h.Posicao, b.Posicao) > 12 || !servidos.Add(h.Id)) continue;
                h.OuviuBardo = true;
                h.Fome = Math.Max(0, h.Fome - 2);
                h.Vida = Math.Min(h.VidaMaxima, h.Vida + 1);
            }
        }
    }

    // ---- feitos e baladas ----

    /// <summary>Olha os heróis de tempos em tempos: um chefe a mais ou um nível redondo viram feito.</summary>
    private void AcompanharOsFeitos()
    {
        foreach (var h in Habitantes)
        {
            if (h.Crianca) continue;
            if (!_vistos.TryGetValue(h.Id, out var visto))
            {
                _vistos[h.Id] = (h.Chefes, h.Nivel);
                // save antigo: quem já tinha derrubado chefes ganha o feito, sem balada
                if (h.Chefes > 0 && !_feitos.ContainsKey(h.Id)) Registrar(h, $"já tinha derrubado {h.Chefes} chefe{(h.Chefes > 1 ? "s" : "")}", cantar: false);
                continue;
            }
            if (h.Chefes > visto.Chefes) Registrar(h, h.Titulo is null ? "derrubou um chefe" : $"derrubou um chefe e virou {h.Titulo}");
            if (h.Nivel >= 10 && h.Nivel / 10 > visto.Nivel / 10) Registrar(h, $"chegou ao nível {h.Nivel}");
            _vistos[h.Id] = (h.Chefes, h.Nivel);
        }
    }

    /// <summary>Guarda o feito (no máximo oito por herói, só nível 5 pra cima) e, se houver bardo, compõe a balada.</summary>
    private bool Registrar(Habitante h, string texto, bool cantar = true)
    {
        if (h.Crianca || h.Nivel < NivelMinimoDoFeito) return false;
        if (!_feitos.TryGetValue(h.Id, out var lista)) _feitos[h.Id] = lista = new List<string>();
        if (lista.Any(l => l.EndsWith(": " + texto))) return false;
        lista.Add($"dia {Dia}: {texto}");
        while (lista.Count > FeitosPorHeroi) lista.RemoveAt(0);
        if (cantar) Compor(h, texto);
        return true;
    }

    private void Compor(Habitante heroi, string texto)
    {
        if (_baladasHoje >= MaximoDeBaladasPorDia) return;
        var bardos = Habitantes.Where(b => b.Oficio == Oficio.Bardo && !b.Crianca && b.Andar == 0 && b.Vida > 0 && b.Id != heroi.Id).ToList();
        if (bardos.Count == 0) return;
        var bardo = bardos[_sorteioLetras.Next(bardos.Count)];
        _baladasHoje++;
        Baladas++;
        GanharExperiencia(bardo, 2);
        Animar("balada nova", 5, 2);
        Anotar($"♪ {bardo.NomeCompleto} compõe a balada de {heroi.NomeCompleto}, que {texto}.", Em(heroi));
    }

    // ---- escritores e livros ----

    private void Escrever(Habitante h, Andar andar)
    {
        if (SubirSeEmCaverna(h, andar)) return;
        if (Distancia(h.Posicao, andar.Chegada) > 6)
        {
            h.Acao = "indo à biblioteca";
            if (!Caminhar(h, andar, Alvo.Subir)) Passear(h, andar);
            return;
        }
        h.Acao = TemBiblioteca ? "escrevendo na biblioteca" : "rabiscando na praça";
    }

    private bool Notavel(Habitante h) =>
        !h.Crianca && h.Vida > 0 && h.Nivel >= NivelMinimoDoFeito && _feitos.TryGetValue(h.Id, out var f) && f.Count > 0 && !_livrosDe.Contains(h.Id);

    /// <summary>Ao meio-dia, cada escritor na biblioteca pode fechar o livro de um herói notável.</summary>
    private void EscreverOsLivros()
    {
        if (!TemBiblioteca) return;
        foreach (var e in Habitantes.Where(e => e.Oficio == Oficio.Escritor && e.Andar == 0 && e.Vida > 0 && e.Acao.StartsWith("escrevendo")).ToList())
        {
            if (_sorteioLetras.Next(2) != 0) continue;
            var heroi = Habitantes.Where(Notavel).OrderByDescending(h => _feitos[h.Id].Count).ThenByDescending(h => h.Nivel).FirstOrDefault();
            if (heroi is null) return;
            Fechar(e, heroi);
        }
    }

    private void Fechar(Habitante escritor, Habitante heroi)
    {
        _livrosDe.Add(heroi.Id);
        Livros++;
        GanharExperiencia(escritor, 3);
        Anotar($"{escritor.NomeCompleto} terminou o livro de {heroi.NomeCompleto}.", Em(heroi));
    }

    /// <summary>A página do livro de um herói (feitos, família, inimigos); nulo se ninguém escreveu ainda.</summary>
    public string? PaginaDe(Habitante h)
    {
        if (!_livrosDe.Contains(h.Id)) return null;
        string Nome(int id) => Parente(id)?.NomeCompleto ?? "(falecido)";
        var familia = new List<string>();
        if (h.ConjugeId != 0) familia.Add("cônjuge " + Nome(h.ConjugeId));
        if (h.MaeId != 0) familia.Add("mãe " + Nome(h.MaeId));
        if (h.PaiId != 0) familia.Add("pai " + Nome(h.PaiId));
        var filhos = Habitantes.Where(f => f.MaeId == h.Id || f.PaiId == h.Id).Select(f => f.Nome).ToList();
        if (filhos.Count > 0) familia.Add("filhos " + string.Join(", ", filhos));
        var inimigos = new List<string>();
        if (h.RivalId != 0) inimigos.Add("rival " + Nome(h.RivalId));
        if (h.Chefes > 0) inimigos.Add($"{h.Chefes} chefe{(h.Chefes > 1 ? "s" : "")} abatido{(h.Chefes > 1 ? "s" : "")}");
        return $"Livro de {h.NomeCompleto}\nFeitos: {string.Join("; ", FeitosDe(h.Id))}\nFamília: {(familia.Count > 0 ? string.Join(" · ", familia) : "sem parentes conhecidos")}\nInimigos: {(inimigos.Count > 0 ? string.Join(" · ", inimigos) : "nenhum declarado")}";
    }

    // ---- o fim do dia: invasão sobrevivida, limpeza e prestígio ----

    private void FecharODiaDasLetras()
    {
        _baladasHoje = 0;
        var vivos = Habitantes.Select(h => h.Id).ToHashSet();
        foreach (var id in _feitos.Keys.Where(id => !vivos.Contains(id)).ToList()) _feitos.Remove(id);
        foreach (var id in _vistos.Keys.Where(id => !vivos.Contains(id)).ToList()) _vistos.Remove(id);
        _livrosDe.RemoveWhere(id => !vivos.Contains(id));

        if (_invasoesVistas < 0) _invasoesVistas = Invasoes;
        else if (Invasoes > _invasoesVistas)
        {
            _invasoesVistas = Invasoes;
            // as duas guerreiras mais fortes que amanheceram de pé
            foreach (var h in Habitantes.Where(h => h.Oficio == Oficio.Guerreira && !h.Crianca && h.Andar == 0 && h.Vida > 0 && h.Nivel >= NivelMinimoDoFeito)
                         .OrderByDescending(h => h.Nivel).Take(2).ToList())
                Registrar(h, $"sobreviveu à invasão {Invasoes}");
        }

        ReceberViajantesDoPrestigio();
    }

    private void ReceberViajantesDoPrestigio()
    {
        var p = Prestigio;
        if (p == 0) return;
        // peregrinos vêm ver os livros e deixam oferenda
        if (_sorteioLetras.Next(100) < p * 6)
        {
            var oferenda = 40 * p;
            Tesouro += oferenda;
            Anotar($"Peregrinos visitam os {Livros} livros da biblioteca e deixam {oferenda} de oferenda.", Praca);
        }
        // e alguns ficam
        if (_sorteioLetras.Next(100) < p * 7) ChegamViajantes();
    }

    private void ChegamViajantes()
    {
        var quantos = 2 + _sorteioLetras.Next(1 + Prestigio);
        var chegaram = 0;
        for (; chegaram < quantos && Habitantes.Count < Math.Min(LimiteDePopulacao, LimiteMaximoDePessoas); chegaram++) Habitantes.Add(NovoHabitante(crianca: false));
        if (chegaram > 0) Anotar($"** A fama dos {Livros} livros atrai {chegaram} viajantes, que fixam moradia na vila. **", Praca);
    }

    // ---- save ----

    /// <summary>Só heróis vivos de nível 5 pra cima, no máximo oito feitos cada, em ordem fixa (o save tem de voltar igual).</summary>
    private Dictionary<int, List<string>> GravarFeitos()
    {
        var saida = new Dictionary<int, List<string>>();
        foreach (var h in Habitantes.Where(h => h.Nivel >= NivelMinimoDoFeito && !h.Crianca && _feitos.ContainsKey(h.Id)).OrderBy(h => h.Id))
            saida[h.Id] = _feitos[h.Id].TakeLast(FeitosPorHeroi).ToList();
        return saida;
    }

    private void RestaurarLetras(Dictionary<int, List<string>>? feitos, int? livros, List<int>? livrosDe)
    {
        foreach (var (id, lista) in feitos ?? new()) _feitos[id] = lista.TakeLast(FeitosPorHeroi).ToList();
        Livros = Math.Max(0, livros ?? 0);
        foreach (var id in livrosDe ?? new()) _livrosDe.Add(id);
    }

    // ---- só para o teste ----

    internal bool RegistrarFeitoParaTeste(Habitante h, string texto) => Registrar(h, texto);
    internal void LiberarBaladasParaTeste() => _baladasHoje = 0;
    internal void ErguerBibliotecaParaTeste() => TemBiblioteca = true;
    internal void AcrescentarLivrosParaTeste(int n) => Livros += n;
    internal int ChegarViajantesParaTeste() { var antes = Habitantes.Count; ChegamViajantes(); return Habitantes.Count - antes; }
}
