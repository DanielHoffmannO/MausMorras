using System.Text.Json;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Magos sombrios levantam os monstros mortos por perto como zumbis (mais fracos e lentos). Matar o mago derruba os zumbis dele.</summary>
public sealed partial class Mundo
{
    public const int ZumbisPorMago = 4;
    public const int ZumbisNoMundo = 24;
    private const int AlcanceDoMago = 10;
    private const int VidaDoCorpo = 800;

    public int MagosDerrubados { get; private set; }
    public int ZumbisLevantados { get; private set; }

    private sealed record MagosSalvos(int Derrubados, int Zumbis);

    [ModuloSalvo("magos")]
    private MagosSalvos GravarMagos() => new(MagosDerrubados, ZumbisLevantados);

    [ModuloSalvo("magos")]
    private void CarregarMagos(JsonElement? dados, Salvo legado)
    {
        var s = LerExtra<MagosSalvos>(dados) ?? new MagosSalvos(legado.MagosDerrubados ?? 0, legado.ZumbisLevantados ?? 0); // save antigo: sem magos nem zumbis
        (MagosDerrubados, ZumbisLevantados) = (s.Derrubados, s.Zumbis);
    }

    private sealed record Corpo(int Andar, Posicao Posicao, Especie Especie, int Vida, int Forca, int Faro, bool Invasor, long Ciclo);

    // só na memória: um save perde os corpos frescos, mas os zumbis já levantados ficam
    private readonly List<Corpo> _corpos = new();
    private readonly Dictionary<int, Monstro> _magos = new();
    private long _ultimoLevantamento = -10000;

    public int ZumbisVivos => Monstros.Sum(l => l.Count(m => m.EhZumbi));

    private Monstro CriarMago(Posicao p, bool invasor)
    {
        var mago = Monstro.Criar(Especie.Mago, p, Ameaca, invasor);
        mago.Id = _proximoId++;
        return mago;
    }

    private void DeixarCorpo(int andar, Monstro m)
    {
        if (m.EhChefe || m.Especie is Especie.Mago or Especie.Zumbi) return;
        _corpos.Add(new Corpo(andar, m.Posicao, m.Especie, Math.Max(m.VidaMaxima, 2), m.Forca, m.Faro, m.Invasor, Ciclo));
        if (_corpos.Count > 60) _corpos.RemoveAt(0);
    }

    /// <summary>Tira um mago de cena: os zumbis dele desabam e a crônica diz quem o derrubou.</summary>
    private void DerrubarMago(Monstro mago, string quem, Lugar? onde)
    {
        MagosDerrubados++;
        var caidos = 0;
        foreach (var lista in Monstros) caidos += lista.RemoveAll(z => z.EhZumbi && z.MagoId == mago.Id);
        _magos.Remove(mago.Id);
        Anotar($"{quem} derruba um mago sombrio" + (caidos > 0 ? $" e {caidos} {(caidos == 1 ? "zumbi desaba" : "zumbis desabam")}." : "."), onde);
    }

    /// <summary>Roda a cada ciclo; o trabalho de verdade é de dez em dez.</summary>
    private void AvancarMagos()
    {
        if (Ciclo % 10 == 0) LevantarZumbis();
    }

    internal void LevantarZumbis()
    {
        _corpos.RemoveAll(c => Ciclo - c.Ciclo > VidaDoCorpo);
        _magos.Clear();
        foreach (var lista in Monstros)
            foreach (var m in lista)
                if (m.Especie == Especie.Mago && m.Vida > 0) _magos[m.Id] = m;

        // zumbi sem mago (mago morto de outro jeito) desaba sem alarde
        foreach (var lista in Monstros) lista.RemoveAll(z => z.EhZumbi && !_magos.ContainsKey(z.MagoId));
        if (_magos.Count == 0 || _corpos.Count == 0) return;

        var total = ZumbisVivos;
        foreach (var mago in _magos.Values)
        {
            if (total >= ZumbisNoMundo) break;
            var andar = Monstros.FindIndex(l => l.Contains(mago));
            if (andar < 0 || Monstros[andar].Count(z => z.EhZumbi && z.MagoId == mago.Id) >= ZumbisPorMago) continue;
            var corpo = _corpos.FirstOrDefault(c => c.Andar == andar && Distancia(c.Posicao, mago.Posicao) <= AlcanceDoMago);
            if (corpo is null) continue;

            _corpos.Remove(corpo);
            var zumbi = Monstro.Reanimar(corpo.Especie, corpo.Posicao, corpo.Vida, corpo.Forca, corpo.Faro, mago.Invasor, mago.Id);
            Monstros[andar].Add(zumbi);
            total++;
            ZumbisLevantados++;
            // a crônica não se enche: o primeiro levantamento de cada mago sempre conta, os outros de tempos em tempos
            if (mago.Levantados++ == 0 || Ciclo - _ultimoLevantamento > 300)
            {
                _ultimoLevantamento = Ciclo;
                Anotar($"Um mago sombrio levanta {Monstro.NomeDa(corpo.Especie)} como zumbi" + (andar == 0 ? "." : $" na caverna {Andares[andar].Nome}."), Em(andar, zumbi.Posicao));
            }
        }
    }

    /// <summary>O zumbi anda devagar: perde metade das jogadas.</summary>
    private bool ZumbiLento(Monstro z) => _random.Next(2) == 0;

    /// <summary>Sem presa à vista, o zumbi fica perto do mago.</summary>
    private Posicao? PassoParaOMago(Monstro z, int andar)
    {
        if (!_magos.TryGetValue(z.MagoId, out var mago) || Distancia(mago.Posicao, z.Posicao) <= 6 || !Monstros[andar].Contains(mago)) return null;
        int dx = Math.Sign(mago.Posicao.X - z.Posicao.X), dy = Math.Sign(mago.Posicao.Y - z.Posicao.Y);
        return z.Posicao + (dx != 0 && (dy == 0 || _random.Next(2) == 0) ? new Posicao(dx, 0) : new Posicao(0, dy));
    }

    // --- ganchos só pro teste -----------------------------------------------------------------
    internal Monstro AcrescentarMagoParaTeste(int andar, Posicao p) { var m = CriarMago(p, false); Monstros[andar].Add(m); return m; }
    internal void DeixarCorpoParaTeste(int andar, Monstro m) => DeixarCorpo(andar, m);
    internal bool InvasaoTrazMagoParaTeste() { Invasoes = Math.Max(Invasoes, 2); var antes = Monstros[0].Count(m => m.Especie == Especie.Mago); Invadir(); return Monstros[0].Count(m => m.Especie == Especie.Mago) > antes; }
    internal void LimparCorposParaTeste() => _corpos.Clear();
    internal void MatarParaTeste(Habitante h, Monstro m) { m.Vida = 1; Lutar(h, m); }
}
