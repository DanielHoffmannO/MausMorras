using Mausmorras.Nucleo.Geracao;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

public sealed partial class Mundo
{
    private static int LotacaoDe(int andar) => 50 + andar * 12;

    private void GerarMundo()
    {
        Andares.Add(GerarVila());
        Monstros[0] = new List<Monstro>();

        for (var n = 1; n < Profundidade; n++)
        {
            Andares.Add(GerarCaverna(n));
            Monstros[n] = new List<Monstro>();
            for (var i = 0; i < LotacaoDe(n); i++) NascerMonstro(n);
        }
        NascerMonstro(Profundidade - 1, Especie.Dragao);
    }

    private Andar GerarVila()
    {
        var (mapa, salas, _) = new GeradorDeVila(densidadeDeArvores: 0.08).Gerar(Largura, Altura, _random);
        var praca = new Posicao(salas[0].X, salas[0].Y);
        var entrada = new Posicao(salas[1].X, salas[1].Y);

        // praça maior que a do jogo original: precisa caber a população inteira
        for (var x = praca.X - 9; x <= praca.X + 9; x++)
            for (var y = praca.Y - 7; y <= praca.Y + 7; y++)
                mapa[x, y] = TipoDeCelula.Chao;
        mapa[entrada.X, entrada.Y] = TipoDeCelula.EntradaMasmorra;
        mapa[praca.X, praca.Y] = TipoDeCelula.Fogueira;

        AbrirLagos(mapa, praca, entrada);

        for (var x = 0; x < Largura; x++)
            for (var y = 0; y < Altura; y++)
                mapa.MarcarExplorada(x, y);
        return new Andar(mapa, new Posicao(praca.X, praca.Y + 2), entrada);
    }

    private void AbrirLagos(MapaDaMasmorra mapa, Posicao praca, Posicao entrada)
    {
        for (var lago = 0; lago < 7; lago++)
        {
            for (var tentativa = 0; tentativa < 50; tentativa++)
            {
                var centro = new Posicao(_random.Next(12, Largura - 12), _random.Next(10, Altura - 10));
                if (Distancia(centro, praca) < 35 || Distancia(centro, entrada) < 18) continue;

                int rx = _random.Next(3, 7), ry = _random.Next(2, 5);
                for (var x = -rx; x <= rx; x++)
                    for (var y = -ry; y <= ry; y++)
                        if (x * x * ry * ry + y * y * rx * rx <= rx * rx * ry * ry)
                            mapa[centro.X + x, centro.Y + y] = TipoDeCelula.Agua;
                break;
            }
        }
    }

    private Andar GerarCaverna(int n)
    {
        var (mapa, salas, _) = new GeradorDeMasmorra(maxSalas: 140, larguraCorredor: 2).Gerar(Largura, Altura, n, _random);
        var chegada = salas[0].Centro;
        mapa[chegada.X, chegada.Y] = TipoDeCelula.SaidaParaVila;

        // o gerador marca uma escada por andar; no último não há pra onde descer
        Posicao? escada = null;
        for (var x = 0; x < Largura; x++)
            for (var y = 0; y < Altura; y++)
                if (mapa[x, y] == TipoDeCelula.Escada)
                {
                    if (n == Profundidade - 1) mapa[x, y] = TipoDeCelula.Chao;
                    else escada = new Posicao(x, y);
                }

        Povoar(mapa, n, chegada);
        return new Andar(mapa, chegada, escada);
    }

    /// <summary>Espalha o que torna uma caverna interessante: cogumelos, cristais, baús, armadilhas...</summary>
    private void Povoar(MapaDaMasmorra mapa, int andar, Posicao chegada)
    {
        void Espalhar(TipoDeCelula tipo, int grupos, int porGrupo)
        {
            for (var g = 0; g < grupos; g++)
            {
                if (SortearChao(mapa, chegada, 12) is not { } c) continue;
                mapa[c.X, c.Y] = tipo;
                for (var i = 1; i < porGrupo; i++)
                {
                    int x = c.X + _random.Next(-2, 3), y = c.Y + _random.Next(-2, 3);
                    if (mapa[x, y] == TipoDeCelula.Chao) mapa[x, y] = tipo;
                }
            }
        }

        Espalhar(TipoDeCelula.Cogumelo, 30, 5);
        Espalhar(TipoDeCelula.Cristal, 6 + andar * 5, 3);
        Espalhar(TipoDeCelula.Armadilha, 12 + andar * 9, 2);
        Espalhar(TipoDeCelula.Bau, 8 + andar * 2, 1);
        Espalhar(TipoDeCelula.Ossos, 14, 3);
        Espalhar(TipoDeCelula.Tocha, 25, 1);
        Espalhar(TipoDeCelula.Altar, 2, 1);
    }

    private Posicao? SortearChao(MapaDaMasmorra mapa, Posicao longeDe, int minimo)
    {
        for (var t = 0; t < 200; t++)
        {
            var p = new Posicao(_random.Next(Largura), _random.Next(Altura));
            if (mapa[p.X, p.Y] == TipoDeCelula.Chao && Distancia(p, longeDe) >= minimo) return p;
        }
        return null;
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
            Monstros[andar].Add(Monstro.Criar(especie.Value, p));
            return;
        }
    }
}
