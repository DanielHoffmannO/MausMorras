using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>As regiões grandes da superfície. Cada bioma tem chão, obstáculos, uma criatura que não sai dele e ruínas com tesouro.</summary>
public enum Bioma { Deserto, Selva, Cogumelos, Tundra, Corrompido, Sagrado }

/// <summary>
/// Os biomas só existem no mapa grande, longe da vila, das cidades, das minas e das bocas das masmorras.
/// Eles só trocam terreno natural (grama, terra, árvore, flor): rio, ponte, estrada, pedra, casas e cidades ficam como estão.
/// </summary>
public sealed partial class Mundo
{
    private const int LarguraMinimaParaBiomas = 800;

    /// <summary>Os baús das ruínas e templos dos biomas (voltam a encher de vez em quando). Vão pro save.</summary>
    private readonly List<Posicao> _tesourosDeBioma = new();
    internal IReadOnlyList<Posicao> TesourosDeBioma => _tesourosDeBioma;
    // retângulo que cobre o chão de cada bioma; refeito olhando o mapa, não vai pro save
    private readonly (int X0, int X1, int Y0, int Y1)?[] _caixaDoBioma = new (int, int, int, int)?[Enum.GetValues<Bioma>().Length];
    private readonly int[] _abatesDeBioma = new int[Enum.GetValues<Bioma>().Length];

    public static Bioma? BiomaDaEspecie(Especie e) => e switch
    {
        Especie.Escorpiao => Bioma.Deserto,
        Especie.AranhaGigante => Bioma.Selva,
        Especie.Esporo => Bioma.Cogumelos,
        Especie.UrsoPolar => Bioma.Tundra,
        Especie.Devorador => Bioma.Corrompido,
        Especie.Unicornio => Bioma.Sagrado,
        _ => null
    };

    private static Especie EspecieDoBioma(Bioma b) => b switch { Bioma.Deserto => Especie.Escorpiao, Bioma.Selva => Especie.AranhaGigante, Bioma.Cogumelos => Especie.Esporo, Bioma.Tundra => Especie.UrsoPolar, Bioma.Corrompido => Especie.Devorador, _ => Especie.Unicornio };
    private static int QuantosDoBioma(Bioma b) => b switch { Bioma.Deserto => 16, Bioma.Selva => 14, Bioma.Cogumelos => 12, Bioma.Tundra => 9, Bioma.Corrompido => 10, _ => 6 };
    private static string LugarDoBioma(Bioma b) => b switch { Bioma.Deserto => "no deserto", Bioma.Selva => "na selva", Bioma.Cogumelos => "no campo de cogumelos", Bioma.Tundra => "na tundra", Bioma.Corrompido => "nas terras corrompidas", _ => "nas terras sagradas" };

    /// <summary>Onde a criatura do bioma pode pisar (ela não sai daí).</summary>
    internal static bool ChaoDoBioma(Bioma b, TipoDeCelula c) => b switch
    {
        Bioma.Deserto => c is TipoDeCelula.Duna or TipoDeCelula.Oasis,
        Bioma.Selva => c is TipoDeCelula.Cipo or TipoDeCelula.Lama,
        Bioma.Cogumelos => c == TipoDeCelula.Micelio,
        Bioma.Tundra => c is TipoDeCelula.Tundra or TipoDeCelula.Gelo,
        Bioma.Corrompido => c == TipoDeCelula.TerraCorrompida,
        _ => c is TipoDeCelula.ChaoSagrado or TipoDeCelula.FlorBrilhante
    };

    private static bool ObstaculoDoBioma(Bioma b, TipoDeCelula c) => b switch
    {
        Bioma.Deserto => c == TipoDeCelula.Cacto,
        Bioma.Selva => c == TipoDeCelula.MataDensa,
        Bioma.Cogumelos => c == TipoDeCelula.CogumeloGigante,
        Bioma.Tundra => c == TipoDeCelula.Pinheiro,
        Bioma.Corrompido => c is TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos,
        _ => c == TipoDeCelula.CristalSagrado
    };

    private static bool DoBioma(Bioma b, TipoDeCelula c) => ChaoDoBioma(b, c) || ObstaculoDoBioma(b, c);

    private static TipoDeCelula ChaoPadraoDoBioma(Bioma b) => b switch { Bioma.Deserto => TipoDeCelula.Duna, Bioma.Corrompido => TipoDeCelula.TerraCorrompida, Bioma.Sagrado => TipoDeCelula.ChaoSagrado, _ => TipoDeCelula.Cipo };

    /// <summary>Quanto de fome a mais o terreno dá por ciclo (calor do deserto, de dia; frio da tundra, mais forte no inverno).</summary>
    private double DesgasteDoTerreno(TipoDeCelula c) => c switch
    {
        TipoDeCelula.Duna => Noite ? 0 : 0.06,
        TipoDeCelula.Tundra or TipoDeCelula.Gelo => Estacao == Estacao.Inverno ? 0.08 : 0.04,
        TipoDeCelula.TerraCorrompida => 0.05, // o chão doente cansa
        _ => 0
    };

    // --- geração ------------------------------------------------------------------------------

    /// <summary>Ruído suave (0 a 1 em torno de 0) pra dar borda natural às manchas; o sal muda o desenho de cada bioma.</summary>
    private static double Ruido(int x, int y, int sal, int tamanho)
    {
        double gx = x / (double)tamanho, gy = y / (double)tamanho;
        int x0 = (int)Math.Floor(gx), y0 = (int)Math.Floor(gy);
        double fx = gx - x0, fy = gy - y0;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        static double Ponto(int i, int j, int s)
        {
            unchecked
            {
                var h = (uint)(i * 374761393 + j * 668265263 + s * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 32767.5 - 1;
            }
        }
        var a = Ponto(x0, y0, sal) + (Ponto(x0 + 1, y0, sal) - Ponto(x0, y0, sal)) * fx;
        var b = Ponto(x0, y0 + 1, sal) + (Ponto(x0 + 1, y0 + 1, sal) - Ponto(x0, y0 + 1, sal)) * fx;
        return a + (b - a) * fy;
    }

    /// <summary>Só no mundo novo (mapa grande): cada bioma ocupa um canto, a uma boa caminhada da vila.</summary>
    private void AbrirBiomas(Andar vila)
    {
        var mapa = vila.Mapa;
        if (mapa.Largura < LarguraMinimaParaBiomas) return;

        var praca = vila.Chegada;
        var cantos = new[] { (1, -1), (1, 1), (-1, 1), (-1, -1) }.OrderBy(_ => _random.Next()).ToArray();
        var todos = Enum.GetValues<Bioma>();
        for (var i = 0; i < 4; i++)
        {
            int rx = _random.Next(120, 155), ry = _random.Next(80, 105);
            int cx = praca.X + cantos[i].Item1 * _random.Next(250, 330), cy = praca.Y + cantos[i].Item2 * _random.Next(150, 205);
            PintarBioma(vila, todos[i], cx, cy, rx, ry, _random.Next());
        }
        // os cantos já têm dono: as terras corrompidas e as sagradas ficam no vão do meio, uma acima e outra abaixo da vila
        var cima = _random.Next(2) == 0;
        foreach (var b in new[] { Bioma.Corrompido, Bioma.Sagrado })
        {
            int rx = _random.Next(80, 96), ry = _random.Next(58, 68);
            int cx = praca.X + _random.Next(-20, 21), cy = Math.Clamp(praca.Y + (cima ? -1 : 1) * _random.Next(250, 262), ry + 12, mapa.Altura - ry - 12);
            PintarBioma(vila, b, cx, cy, rx, ry, _random.Next());
            cima = !cima;
        }

        ReconhecerBiomas();
        foreach (var b in todos)
        {
            if (_caixaDoBioma[(int)b] is null) continue;
            EspalharManchasDoBioma(vila, b);
            var (ruinas, templo) = b switch { Bioma.Deserto => (6, false), Bioma.Selva => (3, true), Bioma.Sagrado => (2, true), _ => (0, false) };
            for (var k = 0; k < ruinas; k++) ErguerRuinaDeBioma(vila, b, templo);
        }
        vila.Reconstruir();
        foreach (var p in _tesourosDeBioma.ToList()) GarantirAcesso(vila, p);
        vila.Reconstruir();
        ReconhecerBiomas();
        AtualizarTesouros();
    }

    private void PintarBioma(Andar vila, Bioma b, int cx, int cy, int rx, int ry, int sal)
    {
        var mapa = vila.Mapa;
        var praca = vila.Chegada;
        for (var x = Math.Max(3, cx - rx - 8); x <= Math.Min(mapa.Largura - 4, cx + rx + 8); x++)
            for (var y = Math.Max(3, cy - ry - 8); y <= Math.Min(mapa.Altura - 4, cy + ry + 8); y++)
            {
                double dx = (x - cx) / (double)rx, dy = (y - cy) / (double)ry;
                var d = Math.Sqrt(dx * dx + dy * dy);
                if (d + 0.28 * Ruido(x, y, sal, 28) + 0.12 * Ruido(x, y, sal + 1, 9) > 1) continue;

                // longe da vila (e das bocas, minas e muralhas, que ficam todas perto dela) e das cidades
                // (a zona das cidades não é mais protegida aqui: elas ficam com o chão do bioma onde estão)
                if (AreaDaVilaProtegida(praca, x, y)) continue;
                var cidade = CidadeNaZona(x, y);

                var atual = mapa[x, y];
                if (b == Bioma.Tundra && atual == TipoDeCelula.Agua)
                {
                    if (cidade is not null) continue;
                    if (Math.Abs(x - (praca.X - 80)) >= 22) mapa[x, y] = TipoDeCelula.Gelo; // o rio (e as pontes) não congela
                    continue;
                }
                if (!(atual is TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera or TipoDeCelula.Flor
                      || b == Bioma.Deserto && atual == TipoDeCelula.Areia)) continue;

                mapa[x, y] = cidade is null ? CelulaDoBioma(b, x, y, sal) : CelulaDeCidadeNoBioma(b, cidade, x, y, sal);
            }
    }

    /// <summary>A vila, as minas e as bocas das masmorras (todas perto da praça) e as cidades: nenhum bioma pinta nem se espalha aí.</summary>
    private bool AreaProtegidaDosBiomas(Posicao praca, int x, int y)
    {
        if (AreaDaVilaProtegida(praca, x, y)) return true;
        return Cidades.Any(c => ((x - c.X) / 38.0) * ((x - c.X) / 38.0) + ((y - c.Y) / 27.0) * ((y - c.Y) / 27.0) < 1);
    }

    private static bool AreaDaVilaProtegida(Posicao praca, int x, int y)
    {
        double vx = (x - praca.X) / 210.0, vy = (y - praca.Y) / 150.0;
        return vx * vx + vy * vy < 1;
    }

    private static TipoDeCelula CelulaDoBioma(Bioma b, int x, int y, int sal)
    {
        var sorte = SementeFixa(x, y) % 100;
        var mancha = (Ruido(x, y, sal + 7, 14) + 1) / 2; // 0 a 1
        if (b == Bioma.Deserto)
            return sorte < 2 || mancha > 0.72 && sorte < 8 ? TipoDeCelula.Cacto : TipoDeCelula.Duna;
        if (b == Bioma.Cogumelos)
            return sorte < 3 || mancha > 0.62 && sorte < 40 ? TipoDeCelula.CogumeloGigante : TipoDeCelula.Micelio;
        if (b == Bioma.Corrompido)
        {
            if (mancha > 0.66 && sorte < 35) return TipoDeCelula.ArvoreRetorcida;
            return sorte < 2 || mancha < 0.25 && sorte < 16 ? TipoDeCelula.Espinhos : TipoDeCelula.TerraCorrompida;
        }
        if (b == Bioma.Sagrado)
        {
            if (sorte < 1 || mancha < 0.18 && sorte < 9) return TipoDeCelula.CristalSagrado;
            return sorte < 6 || mancha > 0.55 && sorte < 30 ? TipoDeCelula.FlorBrilhante : TipoDeCelula.ChaoSagrado;
        }
        if (b == Bioma.Tundra)
            return sorte < 2 || mancha > 0.66 && sorte < 35 ? TipoDeCelula.Pinheiro : TipoDeCelula.Tundra;
        // selva: mata fechada em manchas, cipós e lama no resto
        if (mancha < 0.40) return sorte < 85 ? TipoDeCelula.MataDensa : TipoDeCelula.Cipo;
        if (mancha < 0.72) return sorte < 6 ? TipoDeCelula.MataDensa : TipoDeCelula.Cipo;
        return sorte < 4 ? TipoDeCelula.MataDensa : TipoDeCelula.Lama;
    }

    /// <summary>Oásis no deserto (lagoas), clareiras de lama na selva, lagos congelados na tundra.</summary>
    private void EspalharManchasDoBioma(Andar vila, Bioma b)
    {
        if (b is Bioma.Cogumelos or Bioma.Corrompido or Bioma.Sagrado) return;
        var mapa = vila.Mapa;
        var caixa = _caixaDoBioma[(int)b]!.Value;
        var feitas = 0;
        for (var t = 0; t < 400 && feitas < 6; t++)
        {
            int rx = _random.Next(3, 6), ry = _random.Next(2, 4);
            int cx = _random.Next(caixa.X0, caixa.X1 + 1), cy = _random.Next(caixa.Y0, caixa.Y1 + 1);
            var cabe = true;
            for (var x = -rx - 2; x <= rx + 2 && cabe; x++)
                for (var y = -ry - 2; y <= ry + 2 && cabe; y++)
                    cabe = DoBioma(b, mapa[cx + x, cy + y]) && CidadeNaZona(cx + x, cy + y) is null;
            if (!cabe) continue;
            for (var x = -rx; x <= rx; x++)
                for (var y = -ry; y <= ry; y++)
                    if (x * x * ry * ry + y * y * rx * rx <= rx * rx * ry * ry)
                        mapa[cx + x, cy + y] = b == Bioma.Deserto ? TipoDeCelula.Oasis : b == Bioma.Selva ? TipoDeCelula.Lama : TipoDeCelula.Gelo;
            feitas++;
        }
    }

    /// <summary>Ruína no deserto (muros quebrados, baú no meio) ou templo na selva (muros inteiros, altar que cura e dois baús).</summary>
    private void ErguerRuinaDeBioma(Andar vila, Bioma b, bool templo)
    {
        int largura = templo ? 13 : 9, altura = templo ? 9 : 5;
        var mapa = vila.Mapa;
        var caixa = _caixaDoBioma[(int)b]!.Value;
        for (var t = 0; t < 600; t++)
        {
            int x = _random.Next(caixa.X0 + 2, Math.Max(caixa.X0 + 3, caixa.X1 - largura - 2)), y = _random.Next(caixa.Y0 + 2, Math.Max(caixa.Y0 + 3, caixa.Y1 - altura - 2));
            var livre = true;
            for (var i = -1; i <= largura && livre; i++)
                for (var j = -1; j <= altura && livre; j++)
                    livre = DoBioma(b, mapa[x + i, y + j]) && CidadeNaZona(x + i, y + j) is null;
            if (!livre || _tesourosDeBioma.Any(p => Distancia(p, new Posicao(x, y)) < 30)) continue;

            var chao = ChaoPadraoDoBioma(b);
            for (var i = 0; i < largura; i++)
                for (var j = 0; j < altura; j++)
                {
                    var borda = i == 0 || j == 0 || i == largura - 1 || j == altura - 1;
                    // o meio de cada lado fica aberto: o tesouro nunca fica trancado
                    var muro = borda && i != largura / 2 && j != altura / 2 && (templo || _random.Next(4) != 0);
                    mapa[x + i, y + j] = muro ? TipoDeCelula.ParedeDecorada : !templo && _random.Next(9) == 0 ? TipoDeCelula.Ossos : chao;
                }
            var meio = new Posicao(x + largura / 2, y + altura / 2);
            if (templo)
            {
                mapa[meio.X, meio.Y] = TipoDeCelula.Altar;
                foreach (var lado in new[] { -2, 2 })
                {
                    mapa[meio.X + lado, meio.Y] = TipoDeCelula.Bau;
                    _tesourosDeBioma.Add(new Posicao(meio.X + lado, meio.Y));
                }
            }
            else
            {
                mapa[meio.X, meio.Y] = TipoDeCelula.Bau;
                _tesourosDeBioma.Add(meio);
            }
            return;
        }
    }

    /// <summary>
    /// Se o baú não tem caminho até a praça, abre uma trilha reta até o primeiro lugar de onde se chega
    /// (a trilha só tira o que bloqueia: cacto, mata densa, árvore, pedra e muro de ruína).
    /// </summary>
    private void GarantirAcesso(Andar vila, Posicao de)
    {
        if (vila.Distancia(Alvo.Subir, de) != Andar.SemCaminho) return;
        var mapa = vila.Mapa;
        var alvo = vila.Chegada;
        var p = de;
        // o campo é o de antes da trilha (nada refaz ele aqui), então "alcançável" quer dizer "já era alcançável"
        for (var passos = 0; p != alvo && passos < 2000; passos++)
        {
            p = p.X != alvo.X ? new Posicao(p.X + Math.Sign(alvo.X - p.X), p.Y) : new Posicao(p.X, p.Y + Math.Sign(alvo.Y - p.Y));
            if (vila.Distancia(Alvo.Subir, p) != Andar.SemCaminho) return;
            if (mapa.EhCaminhavel(p)) continue;
            mapa[p.X, p.Y] = mapa[p.X, p.Y] switch
            {
                TipoDeCelula.Cacto => TipoDeCelula.Duna,
                TipoDeCelula.MataDensa => TipoDeCelula.Cipo,
                TipoDeCelula.CogumeloGigante => TipoDeCelula.Micelio,
                TipoDeCelula.Pinheiro => TipoDeCelula.Tundra,
                TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos => TipoDeCelula.TerraCorrompida,
                TipoDeCelula.CristalSagrado => TipoDeCelula.ChaoSagrado,
                TipoDeCelula.Pedra or TipoDeCelula.Veio or TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera or TipoDeCelula.ParedeDecorada => TipoDeCelula.Grama,
                var outro => outro
            };
        }
    }

    /// <summary>Olha o mapa e refaz o que não vai pro save: onde cada bioma está. Vale pro mundo novo e pro save carregado.</summary>
    private void ReconhecerBiomas()
    {
        var todos = Enum.GetValues<Bioma>();
        var doTipo = new int[256];
        Array.Fill(doTipo, -1);
        foreach (var b in todos)
            foreach (var c in Enum.GetValues<TipoDeCelula>())
                if (ChaoDoBioma(b, c)) doTipo[(int)c] = (int)b;

        var caixas = new (int X0, int X1, int Y0, int Y1)?[todos.Length];
        var mapa = Andares[0].Mapa;
        var celulas = mapa.Celulas;
        int largura = mapa.Largura;
        for (var i = 0; i < celulas.Length; i++)
        {
            var b = doTipo[(int)celulas[i]];
            if (b < 0) continue;
            int x = i % largura, y = i / largura;
            var c = caixas[b];
            caixas[b] = c is null ? (x, x, y, y) : (Math.Min(c.Value.X0, x), Math.Max(c.Value.X1, x), Math.Min(c.Value.Y0, y), Math.Max(c.Value.Y1, y));
        }
        for (var b = 0; b < todos.Length; b++) _caixaDoBioma[b] = caixas[b];
    }

    // --- vida nos biomas ----------------------------------------------------------------------

    /// <summary>A criatura de cada bioma nasce no chão dele e se repõe devagar, uma por vez.</summary>
    private void RepovoarBiomas(bool tudoDeUmaVez)
    {
        var mapa = Andares[0].Mapa;
        foreach (var b in Enum.GetValues<Bioma>())
        {
            if (_caixaDoBioma[(int)b] is not { } caixa) continue;
            var especie = EspecieDoBioma(b);
            var faltam = QuantosDoBioma(b) - Monstros[0].Count(m => m.Especie == especie);
            for (var i = 0; i < (tudoDeUmaVez ? faltam : Math.Min(1, faltam)); i++)
                for (var t = 0; t < 300; t++)
                {
                    var p = new Posicao(_random.Next(caixa.X0, caixa.X1 + 1), _random.Next(caixa.Y0, caixa.Y1 + 1));
                    if (!ChaoDoBioma(b, mapa[p.X, p.Y])) continue;
                    Monstros[0].Add(Monstro.Criar(especie, p, Ameaca));
                    break;
                }
        }
    }

    private static int ExperienciaDe(Especie e) => e == Especie.Gosma ? 2 : e == Especie.ReiGoblin ? 14 : e >= Especie.Escorpiao ? 5 + 2 * (e - Especie.Escorpiao) : (int)e + 1;

    /// <summary>O que cada criatura de bioma deixa ao cair, e a notícia na crônica (a primeira de cada tipo e depois uma a cada dez).</summary>
    private void SaquearDoBioma(Habitante h, Monstro m, Bioma b)
    {
        if (b == Bioma.Sagrado) return; // o unicórnio não rende nada: ninguém o caça
        var ouro = b switch { Bioma.Deserto => 10, Bioma.Selva => 14, Bioma.Cogumelos => 12, Bioma.Corrompido => 40, _ => 30 };
        if (b == Bioma.Corrompido) PurificarPerto(m.Posicao);
        Ganhar(Fonte.Saque, ouro);
        h.Carga += 2;
        if (b == Bioma.Tundra) h.Carne += 24; // o urso rende carne e pele
        var n = ++_abatesDeBioma[(int)b];
        if (n == 1 || n % 10 == 0 || b == Bioma.Tundra) Anotar($"{h.NomeCompleto} abate {m.Nome} {LugarDoBioma(b)} ({n} até agora).", Em(h));
    }

    // --- tesouros -----------------------------------------------------------------------------

    private void AtualizarTesouros()
    {
        var vila = Andares[0];
        vila.AtivarTesouros(_tesourosDeBioma.Where(p => vila.Mapa[p.X, p.Y] == TipoDeCelula.Bau));
    }

    /// <summary>Uma vez por dia, um dos baús dos biomas volta a ter tesouro.</summary>
    private void ReporTesouroDosBiomas()
    {
        if (_tesourosDeBioma.Count == 0 || _random.Next(3) != 0) return;
        var mapa = Andares[0].Mapa;
        var p = _tesourosDeBioma[_random.Next(_tesourosDeBioma.Count)];
        if (mapa[p.X, p.Y] is TipoDeCelula.Chao or TipoDeCelula.Duna or TipoDeCelula.Cipo) { mapa[p.X, p.Y] = TipoDeCelula.Bau; AtualizarTesouros(); }
    }

    /// <summary>Só para os testes: enche de novo todos os baús dos biomas (as excursões e os saqueadores esvaziam).</summary>
    internal void EncherBausDeBiomaParaTeste()
    {
        var mapa = Andares[0].Mapa;
        foreach (var p in _tesourosDeBioma)
            if (mapa[p.X, p.Y] is TipoDeCelula.Chao or TipoDeCelula.Duna or TipoDeCelula.Cipo) mapa[p.X, p.Y] = TipoDeCelula.Bau;
        AtualizarTesouros();
    }

    private string NomeDoTesouroPerto(Posicao p)
    {
        var mapa = Andares[0].Mapa;
        foreach (var b in Enum.GetValues<Bioma>())
            for (var dx = -5; dx <= 5; dx++)
                for (var dy = -4; dy <= 4; dy++)
                    if (ChaoDoBioma(b, mapa[p.X + dx, p.Y + dy])) return b switch { Bioma.Deserto => "as ruínas do deserto", Bioma.Sagrado => "o santuário das terras sagradas", _ => "o templo da selva" };
        return "as ruínas distantes";
    }

    /// <summary>
    /// Alguns exploradores experientes saem, de vez em quando, rumo a um baú de bioma: levam ração (a fome não passa de um teto
    /// até voltarem à praça), lutam com o que encontrarem e voltam com o tesouro. Devolve se este ciclo foi gasto nisso.
    /// </summary>
    private bool IrAoTesouroDeBioma(Habitante h, Andar andar)
    {
        if (_tesourosDeBioma.Count == 0 || andar.Distancia(Alvo.Tesouro, h.Posicao) == Andar.SemCaminho) { h.NaExcursao = false; return false; }
        if (!h.NaExcursao)
        {
            if (h.Id % 5 != 0 || h.Nivel < 6 || h.Vida < h.VidaMaxima * 0.85 || h.Fome > 12 || h.Carga > 3 || Noite || Comida < 100) return false;
            if (_random.Next(12) != 0 || Habitantes.Count(x => x.NaExcursao) >= 3) return false;
            Comida -= 20;
            h.NaExcursao = true;
            Anotar($"{h.NomeCompleto} parte com ração rumo a {NomeDoTesouroPerto(MaisPertoDoTesouro(h.Posicao))}.", Em(h));
        }
        h.Acao = "indo às ruínas distantes";
        return Caminhar(h, andar, Alvo.Tesouro);
    }

    private Posicao MaisPertoDoTesouro(Posicao de) => _tesourosDeBioma.OrderBy(p => Distancia(p, de)).First();

    /// <summary>Pisou num baú de bioma: o prêmio é maior, a notícia vai pra crônica e a pessoa volta pra casa.</summary>
    private void SaquearBauDeBioma(Habitante h)
    {
        h.Carga += 4;
        Ganhar(Fonte.Saque, 25);
        h.Voltando = true;
        Anotar($"{h.NomeCompleto} saqueia {NomeDoTesouroPerto(h.Posicao)} e volta com o tesouro.", Em(h));
        AtualizarTesouros();
    }
}
