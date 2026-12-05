using Mausmorras.Nucleo.Geracao;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

public enum Oficio { Explorador, Lenhador, Coletor, Guerreira }

public enum Especie { Rato, Goblin, Orc, Troll, Dragao }

public sealed class Habitante
{
    public required int Id { get; init; }
    public required string Nome { get; init; }
    public required Oficio Oficio { get; init; }
    public Posicao Posicao { get; set; }
    public int Andar { get; set; }
    public int Nivel { get; set; } = 1;
    public int Experiencia { get; set; }
    public int Vida { get; set; } = 30;
    public int VidaMaxima => 25 + Nivel * 6 + (Oficio == Oficio.Guerreira ? 20 : 0);
    public Posicao Rumo { get; set; }
    /// <summary>Passos que faltam numa caminhada solta, antes de voltar ao trabalho.</summary>
    public int Folga { get; set; }
    public int Arma { get; set; }
    public int Armadura { get; set; }
    public double Fome { get; set; }
    public int Carga { get; set; }
    public int Ouro { get; set; }
    public bool Voltando { get; set; }
    public string Acao { get; set; } = "acordando";
}

public sealed class Monstro
{
    public Posicao Posicao { get; set; }
    public int Vida { get; set; }
    public required Especie Especie { get; init; }
    public int Forca { get; init; }
    public int Faro { get; init; }
    public bool Invasor { get; init; }
}

public sealed partial class Mundo
{
    public const int Largura = 240, Altura = 160, Profundidade = 6, Populacao = 150;

    private static readonly string[] NomesFemininos =
    {
        "Ana", "Camila", "Elisa", "Gabi", "Iara", "Karina", "Marina", "Olívia", "Quitéria", "Sofia", "Úrsula", "Wanda",
        "Brígida", "Dandara", "Freya", "Joana", "Luna", "Valquíria"
    };
    private static readonly string[] NomesMasculinos =
    {
        "Bento", "Davi", "Fábio", "Heitor", "João", "Lucas", "Nuno", "Pedro", "Rafa", "Tiago", "Vitor", "Zeca"
    };
    private static readonly string[] Sobrenomes = { "Pedra", "do Vale", "Ferreiro", "da Mata", "Corvo", "Lume", "Rocha", "Brisa" };

    private readonly Random _random;
    private int _proximoId;

    public List<Andar> Andares { get; } = new();
    public List<Habitante> Habitantes { get; } = new();
    public List<Monstro>[] Monstros { get; } = new List<Monstro>[Profundidade];
    public Queue<string> Cronica { get; } = new();
    public long Ciclo { get; private set; }
    public int Comida { get; private set; } = 600;
    public int Madeira { get; private set; }
    public int Tesouro { get; private set; }
    public int Casas { get; private set; }
    public int Mortes { get; private set; }
    public int Abates { get; private set; }
    public int Invasoes { get; private set; }

    public Mundo(int semente)
    {
        _random = new Random(semente);
        Andares.Add(GerarVila());
        Monstros[0] = new List<Monstro>();

        for (var n = 1; n < Profundidade; n++)
        {
            var (mapa, salas, _) = new GeradorDeMasmorra(maxSalas: 140, larguraCorredor: 2).Gerar(Largura, Altura, n, _random);
            var chegada = salas[0].Centro;
            mapa[chegada.X, chegada.Y] = TipoDeCelula.SaidaParaVila;
            Posicao? escada = null;
            for (var x = 0; x < Largura; x++)
                for (var y = 0; y < Altura; y++)
                    if (mapa[x, y] == TipoDeCelula.Escada)
                    {
                        if (n == Profundidade - 1) mapa[x, y] = TipoDeCelula.Chao;
                        else escada = new Posicao(x, y);
                    }
            Povoar(mapa, n, chegada);
            Andares.Add(new Andar(mapa, chegada, escada));
            Monstros[n] = new List<Monstro>();
            for (var i = 0; i < LotacaoDe(n); i++) NascerMonstro(n);
            if (n == Profundidade - 1) NascerMonstro(n, Especie.Dragao);
        }

        for (var i = 0; i < Populacao; i++) NascerHabitante();
        Anotar($"{Populacao} habitantes fundam a vila.");
    }

    private Andar GerarVila()
    {
        var (mapa, salas, _) = new GeradorDeVila(densidadeDeArvores: 0.08).Gerar(Largura, Altura, _random);
        var praca = salas[0] is var s ? new Posicao(s.X, s.Y) : default;
        var entrada = new Posicao(salas[1].X, salas[1].Y);
        // praça maior que a do jogo original: precisa caber a população inteira
        for (var x = praca.X - 9; x <= praca.X + 9; x++)
            for (var y = praca.Y - 7; y <= praca.Y + 7; y++)
                mapa[x, y] = TipoDeCelula.Chao;
        mapa[entrada.X, entrada.Y] = TipoDeCelula.EntradaMasmorra;
        mapa[praca.X, praca.Y] = TipoDeCelula.Fogueira;
        var andar = new Andar(mapa, new Posicao(praca.X, praca.Y + 2), entrada);
        for (var x = 0; x < Largura; x++)
            for (var y = 0; y < Altura; y++)
                mapa.MarcarExplorada(x, y);
        return andar;
    }

    private void NascerHabitante()
    {
        var id = ++_proximoId;
        var casa = Andares[0].Chegada;
        var oficio = (id % 10) switch { 0 => Oficio.Lenhador, 1 or 2 => Oficio.Coletor, 3 or 4 or 5 => Oficio.Guerreira, _ => Oficio.Explorador };
        var nomes = oficio == Oficio.Guerreira || _random.Next(2) == 0 ? NomesFemininos : NomesMasculinos;
        Habitantes.Add(new Habitante
        {
            Id = id,
            Nome = $"{nomes[_random.Next(nomes.Length)]} {Sobrenomes[_random.Next(Sobrenomes.Length)]}",
            Oficio = oficio,
            Posicao = new Posicao(casa.X + _random.Next(-8, 9), casa.Y + _random.Next(-4, 5)),
            Fome = _random.Next(40)
        });
    }

    private static int LotacaoDe(int andar) => 50 + andar * 12;

    private Monstro CriarMonstro(Especie especie, Posicao p, bool invasor = false)
    {
        var (vida, forca, faro) = especie switch
        {
            Especie.Rato => (9, 3, 7),
            Especie.Goblin => (18, 5, 9),
            Especie.Orc => (36, 8, 10),
            Especie.Troll => (75, 12, 8),
            _ => (700, 22, 16)
        };
        return new Monstro { Especie = especie, Posicao = p, Vida = vida, Forca = forca, Faro = faro, Invasor = invasor };
    }

    private void NascerMonstro(int andar, Especie? especie = null)
    {
        var mapa = Andares[andar].Mapa;
        var chegada = Andares[andar].Chegada;
        especie ??= andar switch
        {
            1 => _random.Next(3) == 0 ? Especie.Goblin : Especie.Rato,
            2 => _random.Next(4) == 0 ? Especie.Orc : Especie.Goblin,
            3 => _random.Next(4) == 0 ? Especie.Troll : Especie.Orc,
            _ => _random.Next(2) == 0 ? Especie.Troll : Especie.Orc
        };
        for (var tentativa = 0; tentativa < 200; tentativa++)
        {
            var p = new Posicao(_random.Next(Largura), _random.Next(Altura));
            if (!mapa.EhCaminhavel(p) || Distancia(p, chegada) < 22) continue;
            Monstros[andar].Add(CriarMonstro(especie.Value, p));
            return;
        }
    }

    private void Invadir()
    {
        Invasoes++;
        var vila = Andares[0];
        var boca = vila.Escada!.Value;
        var quantos = Math.Min(70, 14 + Invasoes * 5);
        for (var i = 0; i < quantos; i++)
        {
            // metade sai da caverna, metade vem das bordas do mapa
            var p = i % 2 == 0
                ? new Posicao(boca.X + _random.Next(-4, 5), boca.Y + _random.Next(-2, 5))
                : _random.Next(2) == 0
                    ? new Posicao(_random.Next(2) == 0 ? 2 : Largura - 3, _random.Next(2, Altura - 2))
                    : new Posicao(_random.Next(2, Largura - 2), _random.Next(2) == 0 ? 2 : Altura - 3);
            if (!vila.Mapa.EhCaminhavel(p) || vila.Distancia(Alvo.Subir, p) == Simulacao.Andar.SemCaminho) continue;
            var especie = Invasoes >= 4 && i % 9 == 0 ? Especie.Troll : Invasoes >= 2 && i % 3 == 0 ? Especie.Orc : Especie.Goblin;
            Monstros[0].Add(CriarMonstro(especie, p, invasor: true));
        }
        Anotar($"!! INVASÃO {Invasoes}: monstros atacam a vila !!");
    }

    private void Desabar()
    {
        var n = _random.Next(1, Profundidade);
        var gente = Habitantes.Where(h => h.Andar == n).ToList();
        if (gente.Count == 0) return;
        var centro = gente[_random.Next(gente.Count)].Posicao;
        var andar = Andares[n];
        for (var x = centro.X - 5; x <= centro.X + 5; x++)
            for (var y = centro.Y - 5; y <= centro.Y + 5; y++)
                if (andar.Mapa[x, y] == TipoDeCelula.Chao && _random.Next(3) == 0)
                    andar.Mapa[x, y] = TipoDeCelula.Entulho;
        var feridos = gente.Where(h => Distancia(h.Posicao, centro) <= 7).ToList();
        foreach (var h in feridos) h.Vida -= _random.Next(8, 22);
        Anotar($"!! Desabamento na caverna {n}: {feridos.Count} atingidos.");
    }

    public void Avancar()
    {
        Ciclo++;
        // os campos de distância são recalculados de tempos em tempos, um andar por vez, pra diluir o custo
        if (Ciclo % 4 == 0) Andares[(int)(Ciclo / 4 % Profundidade)].Invalidar();
        var vez = (int)(Ciclo % Profundidade);
        Andares[vez].AtualizarPresas(Monstros[vez].Select(m => m.Posicao));

        if (Ciclo % 900 == 400) Invadir();
        if (Ciclo % 350 == 0) Desabar();

        foreach (var h in Habitantes) Agir(h);
        for (var n = 0; n < Profundidade; n++) MoverMonstros(n);

        foreach (var h in Habitantes.Where(h => h.Vida <= 0).ToList())
        {
            DeixarMarca(h);
            Habitantes.Remove(h);
            Mortes++;
            if (h.Nivel >= 3) Anotar($"{h.Nome} (nível {h.Nivel}) morreu {(h.Andar == 0 ? "defendendo a vila" : $"na caverna {h.Andar}")}.");
        }

        if (Ciclo % (TemTaverna ? 6 : 8) == 0 && Habitantes.Count < LimiteDePopulacao && Comida >= 10)
        {
            Comida -= 10;
            NascerHabitante();
        }

        if (Ciclo % 12 == 0)
            for (var n = 1; n < Profundidade; n++)
                if (Monstros[n].Count(m => m.Especie != Especie.Dragao) < LotacaoDe(n)) NascerMonstro(n);

        if (Ciclo % 3000 == 0 && Monstros[Profundidade - 1].All(m => m.Especie != Especie.Dragao))
        {
            NascerMonstro(Profundidade - 1, Especie.Dragao);
            Anotar("!! Um novo dragão desperta nas profundezas.");
        }

        Evoluir();
    }

    private void Agir(Habitante h)
    {
        if (h.Vida <= 0) return;
        var andar = Andares[h.Andar];
        h.Fome = Math.Min(100, h.Fome + (TemTemplo ? 0.09 : 0.12));
        if (h.Fome >= 100 && Ciclo % 10 == 0) h.Vida--;

        var inimigo = Monstros[h.Andar].FirstOrDefault(m => Distancia(m.Posicao, h.Posicao) <= 1);
        if (inimigo is not null) { Lutar(h, inimigo); return; }

        var limiar = h.Oficio == Oficio.Guerreira ? 0.35 : 0.5;
        if (h.Vida < h.VidaMaxima * limiar || h.Fome > 65 || h.Carga >= 12) h.Voltando = true;

        if (h.Voltando) { Voltar(h, andar); return; }

        if (h.Oficio == Oficio.Guerreira) { Guerrear(h, andar); return; }

        if (h.Folga > 0)
        {
            h.Folga--;
            Passear(h, andar);
            return;
        }

        if (h.Oficio == Oficio.Explorador) Explorar(h, andar);
        else if (h.Andar > 0) h.Voltando = true;
        else Colher(h, andar, h.Oficio == Oficio.Coletor ? Alvo.Comida : Alvo.Madeira);
    }

    private void Guerrear(Habitante h, Andar andar)
    {
        // invasão chama de volta quem está nos andares rasos
        if (h.Andar is 1 or 2 && Monstros[0].Count > 0)
        {
            h.Acao = "correndo pra defender a vila";
            if (h.Posicao == andar.Chegada) Mudar(h, h.Andar - 1, Andares[h.Andar - 1].Escada!.Value);
            else Caminhar(h, andar, Alvo.Subir);
            return;
        }

        var faro = h.Andar == 0 ? Simulacao.Andar.SemCaminho - 1 : 35;
        if (andar.Distancia(Alvo.Monstro, h.Posicao) is > 0 and var d && d <= faro)
        {
            h.Acao = h.Andar == 0 ? "combatendo invasores" : "caçando monstros";
            if (Caminhar(h, andar, Alvo.Monstro)) return;
        }

        // uma em cada três fica de guarda, rondando a vila
        if (h.Andar == 0 && h.Id % 3 == 0)
        {
            h.Acao = "patrulhando a vila";
            if (Distancia(h.Posicao, andar.Chegada) > 40) Caminhar(h, andar, Alvo.Subir);
            else Passear(h, andar);
            return;
        }

        Explorar(h, andar);
    }

    private void Voltar(Habitante h, Andar andar)
    {
        // ferido mas sem fome nem mochila cheia: um acampamento perto evita a viagem até a vila
        if (h.Andar > 0 && _temAcampamento[h.Andar] && h.Fome <= 65 && h.Carga < 12 && andar.Distancia(Alvo.Acampamento, h.Posicao) < 60)
        {
            if (andar.Distancia(Alvo.Acampamento, h.Posicao) <= 3)
            {
                h.Acao = "descansando no acampamento";
                h.Vida = Math.Min(h.VidaMaxima, h.Vida + 3);
                if (h.Vida >= h.VidaMaxima * 0.9) h.Voltando = false;
            }
            else { h.Acao = "indo pro acampamento"; Caminhar(h, andar, Alvo.Acampamento); }
            return;
        }

        if (h.Andar > 0)
        {
            h.Acao = "voltando pra vila";
            if (h.Posicao == andar.Chegada) Mudar(h, h.Andar - 1, Andares[h.Andar - 1].Escada!.Value);
            else Caminhar(h, andar, Alvo.Subir);
            return;
        }

        if (Distancia(h.Posicao, andar.Chegada) > 9)
        {
            h.Acao = "voltando pra praça";
            Caminhar(h, andar, Alvo.Subir);
            return;
        }

        h.Acao = "descansando";
        if (h.Carga > 0)
        {
            if (h.Oficio == Oficio.Coletor) Comida += h.Carga;
            else if (h.Oficio == Oficio.Lenhador) Madeira += h.Carga * 3;
            else { Tesouro += h.Carga * 5; h.Ouro += h.Carga; }
            h.Carga = 0;
        }
        if (h.Fome > 20 && Comida > 0) { Comida--; h.Fome = Math.Max(0, h.Fome - 40); }
        h.Vida = Math.Min(h.VidaMaxima, h.Vida + (TemEnfermaria ? 6 : 3));
        if (TemFerraria && Tesouro >= 60)
        {
            var guerreira = h.Oficio == Oficio.Guerreira;
            if (h.Arma < (guerreira ? 6 : 3)) { h.Arma++; Tesouro -= 60; }
            else if (h.Armadura < (guerreira ? 5 : 3)) { h.Armadura++; Tesouro -= 60; }
        }
        if (h.Vida >= h.VidaMaxima * 0.9 && (h.Fome <= 25 || Comida == 0)) h.Voltando = false;
        else Passear(h, andar);
    }

    private void Explorar(Habitante h, Andar andar)
    {
        // quanto maior o nível, mais fundo o explorador se arrisca; e quando um andar já está quase
        // todo mapeado, a colônia inteira passa pro seguinte
        var fronteira = Enumerable.Range(1, Profundidade - 1)
            .FirstOrDefault(n => Andares[n].TotalExplorado < Andares[n].TotalCaminhavel * 0.9, Profundidade - 1);
        var destino = Math.Max(fronteira, Math.Min(Profundidade - 1, 1 + (h.Nivel - 1) / 2));

        if (h.Andar == 0)
        {
            h.Acao = "indo pra caverna";
            if (h.Posicao == andar.Escada) Mudar(h, 1, Andares[1].Chegada);
            else Caminhar(h, andar, Alvo.Descer);
            return;
        }

        if (andar.Distancia(Alvo.Ouro, h.Posicao) < 14)
        {
            h.Acao = "buscando ouro";
            Caminhar(h, andar, Alvo.Ouro);
            return;
        }

        if (h.Andar < destino && andar.Escada is { } escada)
        {
            h.Acao = "descendo";
            if (h.Posicao == escada) Mudar(h, h.Andar + 1, Andares[h.Andar + 1].Chegada);
            else Caminhar(h, andar, Alvo.Descer);
            return;
        }

        h.Acao = "explorando";
        if (!Caminhar(h, andar, Alvo.Fronteira))
        {
            h.Acao = "rondando";
            Passear(h, andar);
            if (_random.Next(200) == 0) h.Voltando = true;
        }
    }

    private void Colher(Habitante h, Andar andar, Alvo alvo)
    {
        // com o estoque cheio não há por que ficar colhendo: a pessoa passeia pela vila
        if ((alvo == Alvo.Comida ? Comida : Madeira) > 1500)
        {
            h.Acao = "passeando";
            if (Distancia(h.Posicao, andar.Chegada) > 45) Caminhar(h, andar, Alvo.Subir);
            else Passear(h, andar);
            return;
        }
        if (andar.Distancia(alvo, h.Posicao) == 0)
        {
            h.Acao = alvo == Alvo.Comida ? "colhendo frutas" : "cortando madeira";
            if (_random.Next(3) == 0)
            {
                h.Carga += 2;
                h.Folga = _random.Next(8, 30); // e vai procurar outra árvore
                if (alvo == Alvo.Madeira && _random.Next(4) == 0) Derrubar(h.Posicao);
            }
            return;
        }
        h.Acao = alvo == Alvo.Comida ? "procurando frutas" : "procurando madeira";
        if (!Caminhar(h, andar, alvo)) Passear(h, andar);
    }

    private bool Caminhar(Habitante h, Andar andar, Alvo alvo)
    {
        // um desvio ocasional evita que a multidão ande em fila indiana
        if (_random.Next(8) == 0) { Passear(h, andar); return true; }
        if (andar.Passo(alvo, h.Posicao, _random) is not { } p) return false;
        h.Posicao = p;
        if (h.Andar > 0) andar.Revelar(p, 4);
        Pisar(h);
        return true;
    }

    private void Passear(Habitante h, Andar andar)
    {
        // mantém o rumo por um tempo; sorteio a cada passo faz a pessoa só tremer no lugar
        if (h.Rumo == default || _random.Next(7) == 0 || !andar.Mapa.EhCaminhavel(h.Posicao + h.Rumo)) h.Rumo = Sortear();
        var p = h.Posicao + h.Rumo;
        if (!andar.Mapa.EhCaminhavel(p)) return;
        h.Posicao = p;
        if (h.Andar > 0) andar.Revelar(p, 4);
        Pisar(h);
    }

    private void Derrubar(Posicao junto)
    {
        var mapa = Andares[0].Mapa;
        foreach (var d in new[] { new Posicao(1, 0), new Posicao(-1, 0), new Posicao(0, 1), new Posicao(0, -1) })
        {
            var p = junto + d;
            if (mapa[p.X, p.Y] != TipoDeCelula.Arvore) continue;
            mapa[p.X, p.Y] = TipoDeCelula.Grama;
            return;
        }
    }

    private void Mudar(Habitante h, int andar, Posicao destino)
    {
        h.Andar = andar;
        h.Posicao = destino;
        if (andar > 0) Andares[andar].Revelar(destino, 4);
    }

    private void Lutar(Habitante h, Monstro m)
    {
        var guerreira = h.Oficio == Oficio.Guerreira;
        h.Acao = $"lutando contra {NomeDe(m.Especie)}";
        m.Vida -= _random.Next(2, 6) + h.Nivel + h.Arma * 2 + (guerreira ? 5 : 0);
        if (m.Vida > 0) return;

        Monstros[h.Andar].Remove(m);
        Abates++;
        h.Carga += m.Especie == Especie.Dragao ? 100 : 1;
        h.Experiencia += (int)m.Especie + 1;
        if (m.Especie == Especie.Dragao) Anotar($"** {h.Nome} derruba o DRAGÃO! **");
        if (h.Experiencia < h.Nivel * 4) return;
        h.Experiencia = 0;
        h.Nivel++;
        h.Vida = h.VidaMaxima;
        if (h.Nivel % 4 == 0) Anotar($"{h.Nome} chega ao nível {h.Nivel}.");
    }

    private static string NomeDe(Especie e) => e switch
    {
        Especie.Rato => "um rato gigante", Especie.Goblin => "um goblin", Especie.Orc => "um orc",
        Especie.Troll => "um troll", _ => "o DRAGÃO"
    };

    private void MoverMonstros(int n)
    {
        if (Monstros[n].Count == 0) return;
        var andar = Andares[n];
        var presas = Habitantes.Where(h => h.Andar == n && h.Vida > 0).ToList();
        foreach (var m in Monstros[n])
        {
            var presa = presas.MinBy(h => Distancia(h.Posicao, m.Posicao));
            var d = presa is null ? int.MaxValue : Distancia(presa.Posicao, m.Posicao);
            if (d <= 1)
            {
                if (_random.Next(2) == 0)
                    presa!.Vida -= Math.Max(1, _random.Next(m.Forca / 2, m.Forca + 1) - (presa.Oficio == Oficio.Guerreira ? 3 : 0) - presa.Armadura);
                continue;
            }
            if (_random.Next(3) == 0) continue;

            Posicao p;
            if (d <= m.Faro)
            {
                int dx = Math.Sign(presa!.Posicao.X - m.Posicao.X), dy = Math.Sign(presa.Posicao.Y - m.Posicao.Y);
                p = m.Posicao + (dx != 0 && (dy == 0 || _random.Next(2) == 0) ? new Posicao(dx, 0) : new Posicao(0, dy));
            }
            else if (m.Invasor) p = andar.Passo(Alvo.Subir, m.Posicao, _random) ?? m.Posicao + Sortear();
            else p = m.Posicao + Sortear();

            if (andar.Mapa.EhCaminhavel(p) && (n == 0 || p != andar.Chegada)) m.Posicao = p;
        }
    }

    private Posicao Sortear() => _random.Next(4) switch
    {
        0 => new Posicao(1, 0), 1 => new Posicao(-1, 0), 2 => new Posicao(0, 1), _ => new Posicao(0, -1)
    };

    private static int Distancia(Posicao a, Posicao b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private void Anotar(string texto)
    {
        Cronica.Enqueue($"[{Ciclo}] {texto}");
        while (Cronica.Count > 12) Cronica.Dequeue();
    }
}
