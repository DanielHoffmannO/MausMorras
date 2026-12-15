using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Magos sombrios: levantam zumbis fracos, o saque vale mais, há limites, a queda do mago derruba os zumbis e o save guarda tudo.</summary>
    [Prova(130, "magos")]
    private static void ProvarMagos(Mundo m)
    {
        const int A = 1;
        var andar = m.Andares[A];
        var livres = new List<Posicao>();
        for (var dx = -4; dx <= 4; dx++)
            for (var dy = -4; dy <= 4; dy++)
                if (Math.Abs(dx) + Math.Abs(dy) <= 4 && andar.Mapa.EhCaminhavel(andar.Chegada + new Posicao(dx, dy))) livres.Add(andar.Chegada + new Posicao(dx, dy));
        if (livres.Count < 4) throw new Exception("magos: sem chão pra testar");
        var h = m.Habitantes.First(x => !x.Crianca);
        var (andarAntes, posAntes, cargaAntes) = (h.Andar, h.Posicao, h.Carga);
        h.Andar = A; h.Posicao = livres[0];
        m.Monstros[A].Clear(); m.LimparCorposParaTeste();
        Monstro Zumbis1(Monstro mago, int quantos) { for (var i = 0; i < quantos; i++) { m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Orc, livres[i % livres.Count], 1)); m.LevantarZumbis(); } return mago; }

        // 1. levantamento e fraqueza (metade da vida e do dano)
        var mago = m.AcrescentarMagoParaTeste(A, livres[0]);
        var orc = Monstro.Criar(Especie.Orc, livres[1], 1);
        m.DeixarCorpoParaTeste(A, orc);
        m.LevantarZumbis();
        var zumbi = m.Monstros[A].FirstOrDefault(z => z.EhZumbi) ?? throw new Exception("magos: o mago não levantou o orc morto");
        if (zumbi.MagoId != mago.Id || mago.Id == 0 || zumbi.Original != Especie.Orc) throw new Exception("magos: o zumbi não está ligado ao mago");
        if (zumbi.Vida != orc.VidaMaxima / 2 || zumbi.Forca != orc.Forca / 2) throw new Exception($"magos: o zumbi devia ter metade ({zumbi.Vida}/{zumbi.Forca} contra {orc.VidaMaxima}/{orc.Forca})");
        if (!m.Cronica.Any(c => c.Contains("levanta") && c.Contains("zumbi"))) throw new Exception("magos: o levantamento não foi pra crônica");

        var vidaDoZumbi = zumbi.Vida;
        // 2. saque do zumbi vale mais ou igual ao do vivo
        var vivo = Monstro.Criar(Especie.Orc, livres[2], 1);
        m.Monstros[A].Add(vivo);
        h.Carga = 0; var t0 = m.Tesouro;
        m.MatarParaTeste(h, vivo);
        var valorVivo = h.Carga * 5 + (m.Tesouro - t0);
        h.Carga = 0; t0 = m.Tesouro;
        m.MatarParaTeste(h, zumbi);
        var valorZumbi = h.Carga * 5 + (m.Tesouro - t0);
        if (valorZumbi < valorVivo || m.Tesouro <= t0) throw new Exception($"magos: o saque do zumbi ({valorZumbi}) não vale o do vivo ({valorVivo})");
        if (m.Monstros[A].Any(z => z.EhZumbi)) throw new Exception("magos: o zumbi morto continua de pé");

        // 3. limite por mago
        m.Monstros[A].Clear(); m.LimparCorposParaTeste();
        mago = m.AcrescentarMagoParaTeste(A, livres[0]);
        Zumbis1(mago, 12);
        var seus = m.Monstros[A].Count(z => z.EhZumbi && z.MagoId == mago.Id);
        if (seus != Mundo.ZumbisPorMago) throw new Exception($"magos: um mago devia ter {Mundo.ZumbisPorMago} zumbis, tem {seus}");

        // 4. limite no mundo: muitos magos, nunca passa do teto
        m.Monstros[A].Clear(); m.LimparCorposParaTeste();
        for (var i = 0; i < 10; i++) m.AcrescentarMagoParaTeste(A, livres[i % livres.Count]);
        for (var i = 0; i < 50; i++) { m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Goblin, livres[i % livres.Count], 1)); if (i % 5 == 4) for (var k = 0; k < 5; k++) m.LevantarZumbis(); }
        if (m.ZumbisVivos != Mundo.ZumbisNoMundo) throw new Exception($"magos: o teto de zumbis no mundo devia ser {Mundo.ZumbisNoMundo}, está em {m.ZumbisVivos}");

        // 5. a queda do mago derruba só os zumbis dele; zumbi de mago morto sem alarde também some
        m.Monstros[A].Clear(); m.LimparCorposParaTeste(); m.LevantarZumbis();
        var primeiro = m.AcrescentarMagoParaTeste(A, livres[0]);
        var segundo = m.AcrescentarMagoParaTeste(A, livres[1]);
        m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Orc, livres[2], 1));
        m.LevantarZumbis(); // levanta pro primeiro
        for (var i = 0; i < 2; i++) { m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Orc, livres[2], 1)); m.LevantarZumbis(); }
        var doPrimeiro = m.Monstros[A].Count(z => z.EhZumbi && z.MagoId == primeiro.Id);
        var doSegundo = m.Monstros[A].Count(z => z.EhZumbi && z.MagoId == segundo.Id);
        if (doPrimeiro + doSegundo != 3 || doPrimeiro == 0) throw new Exception($"magos: esperava 3 zumbis, achei {doPrimeiro + doSegundo}");
        var derrubados = m.MagosDerrubados;
        m.MatarParaTeste(h, primeiro);
        if (m.Monstros[A].Any(z => z.EhZumbi && z.MagoId == primeiro.Id)) throw new Exception("magos: os zumbis não desabaram com o mago");
        if (m.Monstros[A].Count(z => z.EhZumbi && z.MagoId == segundo.Id) != doSegundo) throw new Exception("magos: a queda de um mago derrubou zumbi de outro");
        if (m.MagosDerrubados != derrubados + 1 || !m.Cronica.Any(c => c.Contains(h.NomeCompleto + " derruba um mago sombrio"))) throw new Exception("magos: a crônica não diz quem derrubou o mago");
        segundo.Vida = 0; // morreu de outro jeito
        m.LevantarZumbis();
        if (m.Monstros[A].Any(z => z.EhZumbi && z.MagoId == segundo.Id)) throw new Exception("magos: zumbi de mago morto ficou de pé");

        // 6. a invasão traz mago
        var veio = false;
        for (var i = 0; i < 8 && !veio; i++) veio = m.InvasaoTrazMagoParaTeste();
        if (!veio) throw new Exception("magos: a invasão não trouxe mago");

        // 7. save ida e volta com zumbis, e save antigo sem os campos novos
        m.Monstros[A].Clear(); m.LimparCorposParaTeste();
        var terceiro = m.AcrescentarMagoParaTeste(A, livres[0]);
        for (var i = 0; i < 2; i++) { m.DeixarCorpoParaTeste(A, Monstro.Criar(Especie.Troll, livres[1], 1.5)); m.LevantarZumbis(); }
        var antes = m.Monstros[A].Where(z => z.EhZumbi).Select(z => (z.Vida, z.Forca, z.Original, z.MagoId)).ToList();
        if (antes.Count != 2) throw new Exception("magos: faltou zumbi pro teste do save");
        var dados = m.Salvar();
        var de = Mundo.Carregar(dados, 5);
        if (!de.Monstros[A].Where(z => z.EhZumbi).Select(z => (z.Vida, z.Forca, z.Original, z.MagoId)).SequenceEqual(antes)) throw new Exception("magos: os zumbis não voltaram do save");
        de.LevantarZumbis();
        if (de.Monstros[A].Count(z => z.EhZumbi) != 2) throw new Exception("magos: o zumbi carregado perdeu o mago");
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("magos: o save com zumbis não volta igual");
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        no.Remove("MagosDerrubados"); no.Remove("ZumbisLevantados"); SemModulo(no, "magos");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 6);
        if (velho.MagosDerrubados != 0 || velho.ZumbisLevantados != 0) throw new Exception("magos: o save antigo trouxe contagem");
        for (var i = 0; i < 300; i++) velho.Avancar();

        m.Monstros[A].Clear();
        (h.Andar, h.Posicao, h.Carga) = (andarAntes, posAntes, cargaAntes);
        Console.WriteLine($"magos ok · zumbi com {vidaDoZumbi} de vida (orc vivo {orc.VidaMaxima}) · saque {valorZumbi} contra {valorVivo} · limites {Mundo.ZumbisPorMago} por mago e {Mundo.ZumbisNoMundo} no mundo · a queda do mago derruba os zumbis · invasão traz mago · save ida e volta");
    }
}
