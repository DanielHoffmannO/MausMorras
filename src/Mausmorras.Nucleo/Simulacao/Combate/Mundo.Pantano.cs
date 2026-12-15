using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

public enum BichoDoBrejo { Sapo, Jacare }

/// <summary>Um bicho que vive no brejo: fica na lama e ataca quem chega perto.</summary>
public sealed class Brejeiro
{
    public BichoDoBrejo Tipo { get; set; }
    public Posicao Posicao { get; set; }
    public int Vida { get; set; }
}

/// <summary>Sapos-gigantes e jacarés dos pântanos: atacam pescadores e exploradores e deixam carne e couro.</summary>
public sealed partial class Mundo
{
    private const int SapoPorPantano = 3, JacarePorPantano = 2;

    public List<Brejeiro> Brejeiros { get; } = new();
    public int BrejeirosAbatidos { get; private set; }
    private bool _brejeirosPovoados;
    private List<Posicao>? _celulasDeBrejo;

    private static int VidaDoBrejeiro(BichoDoBrejo t) => t == BichoDoBrejo.Sapo ? 20 : 60;
    private static int ForcaDoBrejeiro(BichoDoBrejo t) => t == BichoDoBrejo.Sapo ? 4 : 9;
    private static string NomeDoBrejeiro(BichoDoBrejo t) => t == BichoDoBrejo.Sapo ? "um sapo-gigante" : "um jacaré";

    private void AvancarPantano()
    {
        if (Pantanos == 0) return;
        _celulasDeBrejo ??= ListarBrejo();
        if (_celulasDeBrejo.Count == 0) return;
        if (!_brejeirosPovoados) { _brejeirosPovoados = true; if (Brejeiros.Count == 0) RepovoarPantano(tudoDeUmaVez: true); }
        if (Ciclo % 40 == 0) RepovoarPantano();
        if (Brejeiros.Count > 0 && Ciclo % 2 == 0) MoverBrejeiros();
    }

    private List<Posicao> ListarBrejo()
    {
        var mapa = Andares[0].Mapa;
        var lista = new List<Posicao>();
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa[x, y] == TipoDeCelula.Brejo) lista.Add(new Posicao(x, y));
        return lista;
    }

    private void RepovoarPantano(bool tudoDeUmaVez = false)
    {
        foreach (var (tipo, porPantano) in new[] { (BichoDoBrejo.Sapo, SapoPorPantano), (BichoDoBrejo.Jacare, JacarePorPantano) })
        {
            var faltam = porPantano * Pantanos - Brejeiros.Count(b => b.Tipo == tipo);
            for (var i = 0; i < (tudoDeUmaVez ? faltam : Math.Min(1, faltam)); i++)
            {
                var p = _celulasDeBrejo![_random.Next(_celulasDeBrejo.Count)];
                if (Brejeiros.Any(b => b.Posicao == p)) continue;
                Brejeiros.Add(new Brejeiro { Tipo = tipo, Posicao = p, Vida = VidaDoBrejeiro(tipo) });
            }
        }
    }

    private void MoverBrejeiros()
    {
        var mapa = Andares[0].Mapa;
        for (var i = Brejeiros.Count - 1; i >= 0; i--)
        {
            var b = Brejeiros[i];
            var faro = b.Tipo == BichoDoBrejo.Sapo ? 3 : 5;
            Habitante? alvo = null;
            var melhor = faro + 1;
            foreach (var h in Habitantes)
            {
                if (h.Andar != 0 || h.Vida <= 0) continue;
                var d = Distancia(h.Posicao, b.Posicao);
                if (d < melhor) { melhor = d; alvo = h; }
            }

            if (alvo is null)
            {
                // sem ninguém por perto, vagueia devagar pela lama
                if (_random.Next(3) == 0) Pular(b, mapa, b.Posicao + Sortear());
                continue;
            }
            if (melhor > 1)
            {
                int dx = Math.Sign(alvo.Posicao.X - b.Posicao.X), dy = Math.Sign(alvo.Posicao.Y - b.Posicao.Y);
                Pular(b, mapa, b.Posicao + (dx != 0 && (dy == 0 || _random.Next(2) == 0) ? new Posicao(dx, 0) : new Posicao(0, dy)));
                continue;
            }

            // corpo a corpo: o bicho morde e a vítima revida
            if (_random.Next(3) != 0)
            {
                var f = ForcaDoBrejeiro(b.Tipo);
                alvo.Vida -= Math.Max(1, _random.Next(f / 2, f + 1) - alvo.Armadura);
                alvo.Ferimento = b.Tipo == BichoDoBrejo.Sapo ? "engolido pela língua de um sapo-gigante" : "mordido por um jacaré";
            }
            b.Vida -= _random.Next(2, 6) + alvo.Nivel + alvo.Arma * 2 + (alvo.Oficio == Oficio.Guerreira ? 5 : 0);
            if (b.Vida > 0) continue;

            Brejeiros.RemoveAt(i);
            BrejeirosAbatidos++;
            var jacare = b.Tipo == BichoDoBrejo.Jacare;
            alvo.Carne += jacare ? 18 : 6;
            Ganhar(Fonte.Saque, jacare ? 12 : 3); // o couro do jacaré e as pernas do sapo vão pro mercado
            alvo.Voltando = true;
            GanharExperiencia(alvo, jacare ? 4 : 2);
            if (jacare || BrejeirosAbatidos % 10 == 0)
                Anotar($"{alvo.NomeCompleto} abate {NomeDoBrejeiro(b.Tipo)} no pântano.", Em(alvo));
        }
    }

    private void Pular(Brejeiro b, MapaDaMasmorra mapa, Posicao destino)
    {
        if (destino.X < 0 || destino.Y < 0 || destino.X >= mapa.Largura || destino.Y >= mapa.Altura) return;
        if (mapa[destino.X, destino.Y] != TipoDeCelula.Brejo || Brejeiros.Any(o => o.Posicao == destino)) return;
        b.Posicao = destino;
    }
}
