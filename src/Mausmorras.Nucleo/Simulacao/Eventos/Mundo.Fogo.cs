using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>
/// Fogo na superfície. Um raio, o sopro de um dragão ou wyvern, uma salamandra ou uma tocha caída acendem a mata e as casas;
/// o fogo passa de célula em célula (mais depressa no verão e com vento), queima por 2 a 4 passos, fere quem está nele e vira
/// cinzas, terra queimada ou escombros. A chuva apaga. Só as células em chamas são processadas (lista ativa); o resto vive no mapa,
/// então o save leva tudo sozinho e, ao carregar, as listas são refeitas olhando o mapa.
/// </summary>
public sealed partial class Mundo
{
    private const int CiclosPorPassoDoFogo = 5, MaximoDeFogo = 6000;

    private sealed class Brasa
    {
        public TipoDeCelula Origem;
        public int Resta;
    }

    private readonly Dictionary<Posicao, Brasa> _fogo = new();
    // o que queimou e vai voltar: Cinzas viram o que eram em um dia, Queimado (árvore) em três
    private readonly Dictionary<Posicao, (TipoDeCelula Origem, long Quando)> _rebrotes = new();
    private readonly List<Posicao> _escombros = new();
    private int _casasQueimadasNoIncendio, _casasEmEscombros;
    private bool _incendioAtivo;

    internal int CiclosEntrePassosDoFogo => DiaDeVentoAtivo ? 3 : CiclosPorPassoDoFogo;
    /// <summary>Quantos passos o fogo já teve nesta sessão (só da memória; serve pra medir o vento).</summary>
    internal int PassosDeFogoDados { get; private set; }

    /// <summary>Quantas células estão em chamas agora.</summary>
    public int CelulasEmChamas => _fogo.Count;

    private static bool Inflamavel(TipoDeCelula c) =>
        c is TipoDeCelula.Grama or TipoDeCelula.Flor or TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera or TipoDeCelula.Casa or TipoDeCelula.Plantacao;

    private static double ChanceDeAlastrar(TipoDeCelula c) => c switch
    {
        TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera => 0.15,
        TipoDeCelula.Casa => 0.12,
        TipoDeCelula.Plantacao => 0.10,
        _ => 0.06
    };

    /// <summary>Dias de ventania: o fogo anda o dobro a favor do vento.</summary>
    private bool Ventania => Dia % 3 == 0 || Clima == 3 || DiaDeVentoAtivo;
    private Posicao DirecaoDoVento => Lados[(int)(Dia / 3 % 4)];

    private double FatorDeEstacaoNoFogo => Estacao switch { Estacao.Verao => 1.6, Estacao.Outono => 1.2, Estacao.Inverno => 0.5, _ => 1 };

    /// <summary>Acende uma célula da vila, se ela pega fogo; devolve se acendeu.</summary>
    internal bool AcenderFogo(Posicao p, string causa)
    {
        var mapa = Andares[0].Mapa;
        if (_fogo.Count >= MaximoDeFogo || !Inflamavel(mapa[p.X, p.Y])) return false;
        if (!_incendioAtivo)
        {
            _incendioAtivo = true;
            _casasQueimadasNoIncendio = 0;
            Anotar($"!! {causa} e começa um incêndio na mata.", Em(0, p));
        }
        Atear(mapa, p);
        Andares[0].Reconstruir();
        return true;
    }

    private void Atear(MapaDaMasmorra mapa, Posicao p)
    {
        _fogo[p] = new Brasa { Origem = mapa[p.X, p.Y], Resta = _random.Next(2, 5) };
        mapa[p.X, p.Y] = TipoDeCelula.Fogo;
    }

    /// <summary>O sopro de um monstro de fogo: acende a célula do alvo ou uma ao lado.</summary>
    internal void SoprarFogo(Monstro m, Posicao alvo)
    {
        var chance = m.Especie == Especie.Salamandra ? 6 : m.Especie is Especie.Dragao or Especie.Wyvern ? 3 : 0;
        if (chance == 0 || _random.Next(chance) != 0) return;
        var causa = m.Especie == Especie.Dragao ? "O dragão cospe fogo" : m.Especie == Especie.Wyvern ? "Uma wyvern queima a mata" : "Uma salamandra solta faíscas";
        if (AcenderFogo(alvo, causa)) return;
        foreach (var l in Lados) if (AcenderFogo(alvo + l, causa)) return;
    }

    private void AvancarFogo()
    {
        if (Ciclo % CiclosPorPassoDoFogo == 0)
        {
            if (Clima == 3 && _random.Next(50) == 0) CairRaio();
            if (Noite && Ciclo % 250 == 0 && _random.Next(8) == 0) CairTocha();
        }
        // no dia de vento o fogo anda mais depressa (um passo a cada 3 ciclos, em vez de 5)
        if (Ciclo % CiclosEntrePassosDoFogo == 0)
        {
            PassosDeFogoDados++;
            if (_fogo.Count > 0) PassoDoFogo();
        }
        if (Ciclo % 100 == 0) { RebrotarOQueQueimou(); ReconstruirCasas(); }
    }

    private void CairRaio()
    {
        var praca = Andares[0].Chegada;
        var p = new Posicao(praca.X + _random.Next(-90, 91), praca.Y + _random.Next(-60, 61));
        AcenderFogo(p, "Um raio cai");
    }

    private void CairTocha()
    {
        var gente = Habitantes.Where(h => h.Andar == 0 && !h.Crianca && h.Vida > 0).ToList();
        if (gente.Count == 0) return;
        var p = gente[_random.Next(gente.Count)].Posicao;
        const string causa = "Uma tocha cai da mão de alguém";
        if (!AcenderFogo(p, causa)) foreach (var l in Lados) if (AcenderFogo(p + l, causa)) return;
    }

    /// <summary>Um passo: o fogo se alastra, a chuva apaga, o que queimou demais vira cinza, e quem está dentro se fere e corre.</summary>
    internal void PassoDoFogo()
    {
        var mapa = Andares[0].Mapa;
        var apagarPela = Clima switch { 1 => 0.5, 3 => 0.25, 2 => 0.3, _ => 0.0 };
        var mudouPassagem = false;
        var vento = DirecaoDoVento;

        foreach (var (p, brasa) in _fogo.ToArray())
        {
            if (mapa[p.X, p.Y] != TipoDeCelula.Fogo) { _fogo.Remove(p); continue; }
            if (apagarPela > 0 && _random.NextDouble() < apagarPela)
            {
                // a chuva salva o que ainda não tinha queimado
                mapa[p.X, p.Y] = brasa.Origem;
                mudouPassagem = true;
                _fogo.Remove(p);
                continue;
            }
            if (brasa.Resta > 0)
                foreach (var l in Lados)
                {
                    var q = p + l;
                    var alvo = mapa[q.X, q.Y];
                    if (!Inflamavel(alvo) || _fogo.Count >= MaximoDeFogo) continue;
                    var chance = ChanceDeAlastrar(alvo) * FatorDeCasaNoFogo(alvo) * FatorDeEstacaoNoFogo * (Ventania && l == vento ? 2 : 1) * (DiaDeVentoAtivo ? 1.5 : 1);
                    if (_random.NextDouble() < chance) { Atear(mapa, q); mudouPassagem = true; }
                }
            if (--brasa.Resta > 0) continue;

            _fogo.Remove(p);
            mudouPassagem = true;
            switch (brasa.Origem)
            {
                case TipoDeCelula.Casa:
                    mapa[p.X, p.Y] = TipoDeCelula.Entulho;
                    _escombros.Add(p);
                    _casasQueimadasNoIncendio++;
                    break;
                case TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera:
                    mapa[p.X, p.Y] = TipoDeCelula.Queimado;
                    _rebrotes[p] = (brasa.Origem, Ciclo);
                    break;
                default:
                    mapa[p.X, p.Y] = TipoDeCelula.Cinzas;
                    _rebrotes[p] = (brasa.Origem, Ciclo);
                    break;
            }
        }
        if (mudouPassagem) Andares[0].Reconstruir();

        MachucarEFazerFugir(mapa);

        if (_fogo.Count == 0 && _incendioAtivo)
        {
            _incendioAtivo = false;
            if (_casasQueimadasNoIncendio > 0)
            {
                Anotar($"!! O incêndio acabou e destruiu {_casasQueimadasNoIncendio} {(_casasQueimadasNoIncendio == 1 ? "pedaço de casa" : "pedaços de casa")}; a vila vai reconstruir.", Em(0, _escombros[^1]));
                _casasEmEscombros = _escombros.Count;
            }
            else Anotar("O incêndio se apagou.", Praca);
        }
    }

    private void MachucarEFazerFugir(MapaDaMasmorra mapa)
    {
        foreach (var h in Habitantes)
        {
            if (h.Andar != 0 || h.Vida <= 0 || mapa[h.Posicao.X, h.Posicao.Y] != TipoDeCelula.Fogo) continue;
            h.Vida -= _random.Next(1, 4);
            h.Ferimento = "no incêndio";
            bool Saida(Posicao q) => mapa.EhCaminhavel(q) && mapa[q.X, q.Y] != TipoDeCelula.Fogo;
            var saidas = Lados.Select(l => h.Posicao + l).Where(Saida).ToList();
            if (saidas.Count == 0)
                saidas = Lados.SelectMany(l => new[] { h.Posicao + l + l, h.Posicao + l + new Posicao(l.Y, l.X) }).Where(Saida).ToList();
            if (saidas.Count == 0) continue;
            h.Posicao = saidas[_random.Next(saidas.Count)];
            h.Acao = "fugindo do fogo";
        }
    }

    /// <summary>Cinzas viram mato de novo em um dia; árvore queimada rebrota em três.</summary>
    internal void RebrotarOQueQueimou()
    {
        if (_rebrotes.Count == 0) return;
        var mapa = Andares[0].Mapa;
        var prontos = new List<Posicao>();
        foreach (var (p, (origem, quando)) in _rebrotes)
        {
            var atual = mapa[p.X, p.Y];
            if (atual is not (TipoDeCelula.Cinzas or TipoDeCelula.Queimado)) { prontos.Add(p); continue; }
            var tempo = atual == TipoDeCelula.Queimado ? 3 : 1;
            if (Ciclo - quando < tempo * CiclosPorDia) continue;
            if (origem is TipoDeCelula.Arvore or TipoDeCelula.ArvoreFrutifera && Habitantes.Any(h => h.Andar == 0 && h.Posicao == p)) continue;
            mapa[p.X, p.Y] = origem;
            prontos.Add(p);
        }
        foreach (var p in prontos) _rebrotes.Remove(p);
        if (prontos.Count > 0) Andares[0].Reconstruir();
    }

    /// <summary>A vila ergue de novo as casas queimadas, devagar, quando o fogo passou e há madeira (as das cidades vizinhas se refazem sozinhas).</summary>
    internal void ReconstruirCasas()
    {
        if (_escombros.Count == 0 || _fogo.Count > 0) return;
        var mapa = Andares[0].Mapa;
        for (var feitas = 0; feitas < 3 && _escombros.Count > 0;)
        {
            var p = _escombros[0];
            if (mapa[p.X, p.Y] != TipoDeCelula.Entulho) { _escombros.RemoveAt(0); continue; }
            var deGraca = PertoDeCidade(p);
            if (!deGraca && Madeira < 8) return;
            if (Habitantes.Any(h => h.Andar == 0 && h.Posicao == p) || Monstros[0].Any(m => m.Ocupa(p))) return;
            if (!deGraca) Madeira -= 8;
            mapa[p.X, p.Y] = TipoDeCelula.Casa;
            _escombros.RemoveAt(0);
            feitas++;
            Andares[0].Reconstruir();
        }
        if (_escombros.Count == 0 && _casasEmEscombros > 0)
        {
            Anotar("++ A vila reconstrói as casas queimadas.", Praca);
            _casasEmEscombros = 0;
        }
    }

    /// <summary>Depois de carregar um save: refaz as listas olhando o mapa (fogo no meio de tudo continua queimando).</summary>
    private void ReconhecerFogo()
    {
        var mapa = Andares[0].Mapa;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                switch (mapa[x, y])
                {
                    case TipoDeCelula.Fogo: _fogo[new Posicao(x, y)] = new Brasa { Origem = TipoDeCelula.Grama, Resta = _random.Next(1, 4) }; _incendioAtivo = true; break;
                    case TipoDeCelula.Queimado: _rebrotes[new Posicao(x, y)] = (TipoDeCelula.Arvore, Ciclo); break;
                    case TipoDeCelula.Cinzas: _rebrotes[new Posicao(x, y)] = (TipoDeCelula.Grama, Ciclo); break;
                    case TipoDeCelula.Entulho: _escombros.Add(new Posicao(x, y)); break;
                }
        _casasEmEscombros = _escombros.Count;
    }

    /// <summary>Só para os testes: força o céu.</summary>
    internal void ForcarClima(int clima) => Clima = clima;

    /// <summary>Só para os testes: pula o relógio (o que queimou volta com o tempo).</summary>
    internal void ForcarCiclo(long ciclo) => Ciclo = ciclo;

    /// <summary>Só para os testes: enche o paiol.</summary>
    internal void DarMadeira(int quanto) => Madeira += quanto;
}
