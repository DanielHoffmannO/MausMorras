using Mausmorras.Nucleo.Geracao;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

public enum Oficio { Explorador, Lenhador, Coletor }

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
    public int VidaMaxima => 25 + Nivel * 5;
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
    public int Forca { get; init; }
}

public sealed class Mundo
{
    public const int Largura = 240, Altura = 160, Profundidade = 6, Populacao = 150;

    private static readonly string[] Nomes =
    {
        "Ana", "Bento", "Camila", "Davi", "Elisa", "Fábio", "Gabi", "Heitor", "Iara", "João", "Karina", "Lucas",
        "Marina", "Nuno", "Olívia", "Pedro", "Quitéria", "Rafa", "Sofia", "Tiago", "Úrsula", "Vitor", "Wanda", "Zeca"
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
            Andares.Add(new Andar(mapa, chegada, escada));
            Monstros[n] = new List<Monstro>();
            for (var i = 0; i < 30 + n * 10; i++) NascerMonstro(n);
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
        Habitantes.Add(new Habitante
        {
            Id = id,
            Nome = $"{Nomes[_random.Next(Nomes.Length)]} {Sobrenomes[_random.Next(Sobrenomes.Length)]}",
            Oficio = (id % 5) switch { 0 => Oficio.Lenhador, 1 or 2 => Oficio.Coletor, _ => Oficio.Explorador },
            Posicao = new Posicao(casa.X + _random.Next(-8, 9), casa.Y + _random.Next(-4, 5)),
            Fome = _random.Next(40)
        });
    }

    private void NascerMonstro(int andar)
    {
        var mapa = Andares[andar].Mapa;
        var chegada = Andares[andar].Chegada;
        for (var tentativa = 0; tentativa < 200; tentativa++)
        {
            var p = new Posicao(_random.Next(Largura), _random.Next(Altura));
            if (!mapa.EhCaminhavel(p) || Distancia(p, chegada) < 20) continue;
            Monstros[andar].Add(new Monstro { Posicao = p, Vida = 10 + andar * 6, Forca = 1 + andar });
            return;
        }
    }

    public void Avancar()
    {
        Ciclo++;
        // os campos de distância são recalculados de tempos em tempos, um andar por vez, pra diluir o custo
        if (Ciclo % 4 == 0) Andares[(int)(Ciclo / 4 % Profundidade)].Invalidar();

        foreach (var h in Habitantes) Agir(h);
        for (var n = 1; n < Profundidade; n++) MoverMonstros(n);

        foreach (var h in Habitantes.Where(h => h.Vida <= 0).ToList())
        {
            Habitantes.Remove(h);
            Mortes++;
            Anotar($"{h.Nome} (nível {h.Nivel}) morreu no andar {h.Andar}.");
        }

        if (Ciclo % 10 == 0 && Habitantes.Count < Populacao && Comida >= 10)
        {
            Comida -= 10;
            NascerHabitante();
            Anotar($"{Habitantes[^1].Nome} chega à vila.");
        }

        if (Ciclo % 50 == 0)
            for (var n = 1; n < Profundidade; n++)
                if (Monstros[n].Count < 30 + n * 10) NascerMonstro(n);

        if (Madeira >= 30 && Casas < 80) Construir();
    }

    private void Agir(Habitante h)
    {
        var andar = Andares[h.Andar];
        h.Fome = Math.Min(100, h.Fome + 0.08);
        if (h.Fome >= 100 && Ciclo % 10 == 0) h.Vida--;

        var inimigo = Monstros[h.Andar].FirstOrDefault(m => Distancia(m.Posicao, h.Posicao) <= 1);
        if (inimigo is not null) { Lutar(h, inimigo); return; }

        if (h.Vida < h.VidaMaxima * 0.45 || h.Fome > 65 || h.Carga >= 12) h.Voltando = true;

        if (h.Voltando) { Voltar(h, andar); return; }

        if (h.Oficio == Oficio.Explorador) Explorar(h, andar);
        else if (h.Andar > 0) h.Voltando = true;
        else Colher(h, andar, h.Oficio == Oficio.Coletor ? Alvo.Comida : Alvo.Madeira);
    }

    private void Voltar(Habitante h, Andar andar)
    {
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
            else if (h.Oficio == Oficio.Lenhador) Madeira += h.Carga;
            else { Tesouro += h.Carga * 5; h.Ouro += h.Carga; }
            h.Carga = 0;
        }
        if (h.Fome > 20 && Comida > 0) { Comida--; h.Fome = Math.Max(0, h.Fome - 25); }
        if (Ciclo % 2 == 0) h.Vida = Math.Min(h.VidaMaxima, h.Vida + 2);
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

        if (andar.Distancia(Alvo.Ouro, h.Posicao) < 25)
        {
            h.Acao = "buscando ouro";
            Caminhar(h, andar, Alvo.Ouro);
            if (andar.Mapa[h.Posicao.X, h.Posicao.Y] is TipoDeCelula.Ouro or TipoDeCelula.Item)
            {
                andar.Mapa[h.Posicao.X, h.Posicao.Y] = TipoDeCelula.Chao;
                h.Carga += 3;
            }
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
        if (andar.Distancia(alvo, h.Posicao) == 0)
        {
            h.Acao = alvo == Alvo.Comida ? "colhendo frutas" : "cortando madeira";
            if (_random.Next(6) == 0) h.Carga++;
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
        return true;
    }

    private void Passear(Habitante h, Andar andar)
    {
        var p = h.Posicao + Sortear();
        if (!andar.Mapa.EhCaminhavel(p)) return;
        h.Posicao = p;
        if (h.Andar > 0) andar.Revelar(p, 4);
    }

    private void Mudar(Habitante h, int andar, Posicao destino)
    {
        h.Andar = andar;
        h.Posicao = destino;
        if (andar > 0) Andares[andar].Revelar(destino, 4);
    }

    private void Lutar(Habitante h, Monstro m)
    {
        h.Acao = "lutando";
        m.Vida -= _random.Next(2, 5) + h.Nivel;
        if (m.Vida > 0)
        {
            if (_random.Next(2) == 0) h.Vida -= _random.Next(1, m.Forca + 2);
            return;
        }

        Monstros[h.Andar].Remove(m);
        Abates++;
        h.Carga++;
        h.Experiencia += h.Andar * 2;
        if (h.Experiencia < h.Nivel * 4) return;
        h.Experiencia = 0;
        h.Nivel++;
        h.Vida = h.VidaMaxima;
        if (h.Nivel % 3 == 0) Anotar($"{h.Nome} chega ao nível {h.Nivel}.");
    }

    private void MoverMonstros(int n)
    {
        if (Ciclo % 2 != 0) return;
        var presas = Habitantes.Where(h => h.Andar == n).ToList();
        foreach (var m in Monstros[n])
        {
            var presa = presas.MinBy(h => Distancia(h.Posicao, m.Posicao));
            var passo = Sortear();
            if (presa is not null && Distancia(presa.Posicao, m.Posicao) is var d && d <= 7)
            {
                if (d <= 1) continue;
                int dx = Math.Sign(presa.Posicao.X - m.Posicao.X), dy = Math.Sign(presa.Posicao.Y - m.Posicao.Y);
                passo = dx != 0 && (dy == 0 || _random.Next(2) == 0) ? new Posicao(dx, 0) : new Posicao(0, dy);
            }
            var p = m.Posicao + passo;
            if (Andares[n].Mapa.EhCaminhavel(p) && p != Andares[n].Chegada) m.Posicao = p;
        }
    }

    private void Construir()
    {
        var mapa = Andares[0].Mapa;
        var centro = Andares[0].Chegada;
        for (var tentativa = 0; tentativa < 100; tentativa++)
        {
            int x = centro.X + _random.Next(-30, 31), y = centro.Y + _random.Next(-22, 23);
            var p = new Posicao(x, y);
            if (Distancia(p, centro) < 14 || Distancia(p, Andares[0].Escada!.Value) < 4) continue;
            // só constrói com folga em volta, pra nunca fechar uma passagem
            var livre = true;
            for (var i = -1; i <= 1; i++)
                for (var j = -1; j <= 1; j++)
                    livre &= mapa[x + i, y + j] is TipoDeCelula.Grama or TipoDeCelula.Chao;
            if (!livre || Habitantes.Any(h => h.Andar == 0 && h.Posicao == p)) continue;
            mapa[x, y] = TipoDeCelula.Casa;
            Madeira -= 30;
            Casas++;
            Anotar($"Uma casa nova fica pronta ({Casas}).");
            return;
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
