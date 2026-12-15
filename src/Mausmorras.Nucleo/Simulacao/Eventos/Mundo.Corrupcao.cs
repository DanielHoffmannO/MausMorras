using System.Text.Json;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Os dois biomas "vivos": as terras corrompidas, que se espalham bem devagar (uma célula por vez, até um teto) e recuam quando
/// alguém abate um devorador, e as terras sagradas, onde o unicórnio cura e deixa pó de quem passa por perto.
/// Tudo vive no mapa (a corrupção é só um contador), então o save leva o estado sozinho.
/// </summary>
public sealed partial class Mundo
{
    /// <summary>Quantas células a corrupção pode tomar além do que nasceu com o mundo (cada devorador abatido devolve algumas).</summary>
    private const int TetoDaCorrupcao = 1500;

    private int _corrupcaoEspalhada;

    private sealed record CorrupcaoSalva(int Espalhada);

    [ModuloSalvo("corrupcao")]
    private CorrupcaoSalva GravarCorrupcao() => new(_corrupcaoEspalhada);

    [ModuloSalvo("corrupcao")]
    private void CarregarCorrupcao(JsonElement? dados, Salvo legado) =>
        _corrupcaoEspalhada = LerExtra<CorrupcaoSalva>(dados)?.Espalhada ?? legado.CorrupcaoEspalhada ?? 0; // save antigo: sem biomas
    private int _bencaosDeUnicornio;

    public int CorrupcaoEspalhada => _corrupcaoEspalhada;

    private static bool Corrompida(TipoDeCelula c) => c is TipoDeCelula.TerraCorrompida or TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos;

    private static bool PodeAdoecer(TipoDeCelula c) =>
        c is TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera or TipoDeCelula.Flor;

    /// <summary>Raramente (uma tentativa a cada 40 ciclos, que costuma falhar): uma célula de mata ou grama colada na corrupção adoece.</summary>
    private void AvancarCorrupcao()
    {
        if (Ciclo % 40 != 7 || _random.Next(2) != 0) return;
        EspalharCorrupcao(40);
    }

    /// <summary>Tenta adoecer uma célula; devolve se conseguiu. Respeita o teto e as áreas protegidas (vila, cidades).</summary>
    internal bool EspalharCorrupcao(int tentativas)
    {
        if (_corrupcaoEspalhada >= TetoDaCorrupcao || _caixaDoBioma[(int)Bioma.Corrompido] is not { } caixa) return false;
        var vila = Andares[0];
        var mapa = vila.Mapa;
        for (var t = 0; t < tentativas; t++)
        {
            int x = _random.Next(caixa.X0 - 4, caixa.X1 + 5), y = _random.Next(caixa.Y0 - 4, caixa.Y1 + 5);
            if (!PodeAdoecer(mapa[x, y]) || !Lados.Any(l => Corrompida(mapa[x + l.X, y + l.Y]))) continue;
            if (AreaProtegidaDosBiomas(vila.Chegada, x, y)) continue;

            var sorte = _random.Next(100);
            mapa[x, y] = sorte < 70 ? TipoDeCelula.TerraCorrompida : sorte < 85 ? TipoDeCelula.ArvoreRetorcida : TipoDeCelula.Espinhos;
            _caixaDoBioma[(int)Bioma.Corrompido] = (Math.Min(caixa.X0, x), Math.Max(caixa.X1, x), Math.Min(caixa.Y0, y), Math.Max(caixa.Y1, y));
            if (++_corrupcaoEspalhada % 250 == 1) Anotar($"!! A corrupção avança: já são {_corrupcaoEspalhada} células tomadas além da fronteira.", Em(0, new Posicao(x, y)));
            return true;
        }
        return false;
    }

    /// <summary>Um devorador que cai deixa o chão em volta limpo: terra doente vira grama, árvore torta vira árvore, espinho some.</summary>
    private void PurificarPerto(Posicao p)
    {
        var mapa = Andares[0].Mapa;
        var limpas = 0;
        for (var dx = -3; dx <= 3; dx++)
            for (var dy = -3; dy <= 3; dy++)
            {
                var c = mapa[p.X + dx, p.Y + dy];
                if (!Corrompida(c)) continue;
                mapa[p.X + dx, p.Y + dy] = c == TipoDeCelula.ArvoreRetorcida ? TipoDeCelula.Arvore : TipoDeCelula.Grama;
                limpas++;
            }
        // a conta fecha: a área nunca passa do que nasceu mais o teto
        _corrupcaoEspalhada = Math.Max(0, _corrupcaoEspalhada - limpas);
    }

    /// <summary>
    /// O unicórnio nunca ataca. Quem passa a duas casas dele sai curado e descansado, e às vezes ele deixa pó que a vila vende.
    /// Cada unicórnio só abençoa uma vez a cada 30 passeios. Devolve se abençoou.
    /// </summary>
    internal bool Abencoar(Monstro unicornio, Habitante h)
    {
        if (unicornio.Alerta > 0 || h.Vida <= 0 || unicornio.DistanciaAte(h.Posicao) > 2) return false;
        var ferida = h.Vida < h.VidaMaxima;
        var po = _random.Next(3) == 0;
        if (!ferida && !po) return false;
        unicornio.Alerta = 30;
        h.Vida = h.VidaMaxima;
        h.Fome = Math.Max(0, h.Fome - 15);
        if (po)
        {
            h.Carga += 2;
            Ganhar(Fonte.Saque, 15);
        }
        if (++_bencaosDeUnicornio is 1 || _bencaosDeUnicornio % 10 == 0)
            Anotar($"{h.NomeCompleto} é abençoado por um unicórnio nas terras sagradas{(po ? " e leva um pouco do pó dele" : "")} ({_bencaosDeUnicornio} até agora).", Em(h));
        return true;
    }

    /// <summary>O passeio do unicórnio: devagar, só no chão sagrado, e quem estiver perto leva a bênção.</summary>
    private void PassearUnicornio(Monstro m, Andar andar, Dictionary<int, List<Habitante>> blocos)
    {
        if (m.Alerta > 0) m.Alerta--;
        else
        {
            int bx = m.Posicao.X >> 5, by = m.Posicao.Y >> 5;
            for (var j = by - 1; j <= by + 1; j++)
                for (var i = bx - 1; i <= bx + 1; i++)
                    if (blocos.TryGetValue(j * 4096 + i, out var vizinhos))
                        foreach (var h in vizinhos)
                            if (Abencoar(m, h)) return;
        }
        if (_random.Next(3) != 0) return;
        var destino = m.Posicao + Sortear();
        if (ChaoDoBioma(Bioma.Sagrado, andar.Mapa[destino.X, destino.Y])) m.Posicao = destino;
    }
}
