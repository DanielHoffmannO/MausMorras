using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>O que impede o mapa de entupir com o tempo: trilhas que somem e limites pro que brota.</summary>
public sealed partial class Mundo
{
    private const int PisadasParaTrilha = 45;
    private const int PisadasParaManterTrilha = 8;
    private const int MaximoDeTumulos = 60;

    /// <summary>Uma vez por dia: trilha pouco usada volta a ser grama, e os túmulos mais antigos somem no mato.</summary>
    private void DesgastarVila()
    {
        var mapa = Andares[0].Mapa;
        var tumulos = new List<Posicao>();
        for (var x = 0; x < LarguraDaVila; x++)
            for (var y = 0; y < AlturaDaVila; y++)
            {
                var i = y * LarguraDaVila + x;
                _pisadas[i] /= 2;
                if (mapa[x, y] == TipoDeCelula.Terra && _pisadas[i] < PisadasParaManterTrilha) mapa[x, y] = TipoDeCelula.Grama;
                else if (mapa[x, y] == TipoDeCelula.Tumulo) tumulos.Add(new Posicao(x, y));
            }
        Aparar(mapa, tumulos, MaximoDeTumulos, TipoDeCelula.Grama);
    }

    /// <summary>Cada caverna comporta mais ou menos o que tinha quando foi aberta; o excesso some.</summary>
    private void FaxinarCaverna(Andar andar)
    {
        var d = andar.Profundidade;
        var tetos = new Dictionary<TipoDeCelula, int>
        {
            [TipoDeCelula.Cogumelo] = 150,
            [TipoDeCelula.Cristal] = (6 + d * 5) * 3,
            [TipoDeCelula.Armadilha] = (12 + d * 9) * 2,
            [TipoDeCelula.Bau] = 8 + d * 2
        };
        var achados = tetos.Keys.ToDictionary(tipo => tipo, _ => new List<Posicao>());
        for (var x = 0; x < andar.Mapa.Largura; x++)
            for (var y = 0; y < andar.Mapa.Altura; y++)
                if (achados.TryGetValue(andar.Mapa[x, y], out var lista)) lista.Add(new Posicao(x, y));

        foreach (var (tipo, lista) in achados) Aparar(andar.Mapa, lista, tetos[tipo], TipoDeCelula.Chao);
    }

    private void Aparar(MapaDaMasmorra mapa, List<Posicao> posicoes, int teto, TipoDeCelula no)
    {
        while (posicoes.Count > teto)
        {
            var i = _random.Next(posicoes.Count);
            mapa[posicoes[i].X, posicoes[i].Y] = no;
            posicoes[i] = posicoes[^1];
            posicoes.RemoveAt(posicoes.Count - 1);
        }
    }
}
