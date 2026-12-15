using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Luta dinâmica: empurrão (lava, parede, chefe), investida, esquiva, recuo, e o mundo segue estável com e sem elas.</summary>
    [Prova(140, "luta")]
    private static void ProvarLuta(Mundo mundo)
    {
        var m = new Mundo(21);
        var mapa = m.Andares[0].Mapa;
        const int OX = 60, OY = 60;
        for (var x = OX; x < OX + 30; x++) for (var y = OY; y < OY + 14; y++) mapa[x, y] = TipoDeCelula.Grama;
        foreach (var antigo in m.Monstros[0].Where(k => k.Posicao.X >= OX - 5 && k.Posicao.X < OX + 35 && k.Posicao.Y >= OY - 5 && k.Posicao.Y < OY + 20).ToList()) m.Monstros[0].Remove(antigo);

        var gente = m.Habitantes.Where(h => !h.Crianca).Take(2).ToList();
        var g = gente[0]; var leve = gente[1];
        g.Oficio = Oficio.Guerreira; g.Andar = 0; g.Expedicao = false; g.Nivel = 5; g.Armadura = 0; g.Vida = g.VidaMaxima;
        leve.Oficio = Oficio.Coletor; leve.Andar = 0; leve.Expedicao = false; leve.Armadura = 0; leve.Vida = leve.VidaMaxima;
        Monstro Criar(Especie e, int x, int y) { var k = Monstro.Criar(e, new Posicao(x, y), 1.0, invasor: true); m.Monstros[0].Add(k); return k; }
        void Limpar(int x0, int x1, int y) { for (var x = x0; x <= x1; x++) mapa[x, y] = TipoDeCelula.Grama; }

        // empurrão na lava: o inimigo cai nela e leva dano extra; a crônica anota
        var y0 = OY + 2;
        Limpar(OX, OX + 20, y0); mapa[OX + 7, y0] = TipoDeCelula.Lava; mapa[OX + 8, y0] = TipoDeCelula.Lava;
        g.Posicao = new Posicao(OX + 5, y0);
        var orc = Criar(Especie.Troll, OX + 6, y0);
        var vida = orc.Vida;
        if (!m.Empurrar(g, orc)) throw new Exception("luta: o empurrão não aconteceu");
        if (orc.Posicao != new Posicao(OX + 7, y0)) throw new Exception("luta: o inimigo não caiu na lava");
        if (orc.Vida >= vida && m.Monstros[0].Contains(orc)) throw new Exception("luta: a lava não machucou");
        if (m.EmpurroesNoPerigo != 1 || !m.Cronica.Any(c => c.Contains("na lava"))) throw new Exception("luta: empurrão na lava sem contagem ou sem crônica");
        if (!m.Efeitos.Any(e => e.Tipo == Mundo.EfeitoChama && e.X == OX + 7)) throw new Exception("luta: sem clarão na lava");

        // quem é de fogo não se queima
        var sal = Criar(Especie.Salamandra, OX + 6, y0);
        var antesSal = m.EmpurroesNoPerigo;
        m.Empurrar(g, sal);
        if (m.EmpurroesNoPerigo != antesSal) throw new Exception("luta: salamandra queimou na lava");

        // parede: o inimigo bate e fica onde está
        var y1 = OY + 4;
        Limpar(OX, OX + 20, y1); mapa[OX + 7, y1] = TipoDeCelula.Parede;
        g.Posicao = new Posicao(OX + 5, y1);
        var goblin = Criar(Especie.Orc, OX + 6, y1);
        vida = goblin.Vida;
        m.Empurrar(g, goblin);
        if (goblin.Posicao != new Posicao(OX + 6, y1) || goblin.Vida >= vida && m.Monstros[0].Contains(goblin)) throw new Exception("luta: parede não segurou ou não machucou");
        if (!m.Efeitos.Any(e => e.Tipo == Mundo.EfeitoBatida)) throw new Exception("luta: sem efeito de batida");

        // chão aberto: desloca uma ou duas casas; chefe grande não sai do lugar
        var y2 = OY + 6;
        Limpar(OX, OX + 20, y2);
        g.Posicao = new Posicao(OX + 5, y2);
        var rato = Criar(Especie.Orc, OX + 6, y2);
        rato.Vida = 100000;
        m.Empurrar(g, rato);
        if (rato.Posicao.X is not (OX + 7 or OX + 8) || rato.Posicao.Y != y2) throw new Exception("luta: empurrão em chão aberto errou");
        var gigante = Criar(Especie.Gigante, OX + 10, y2);
        g.Posicao = new Posicao(OX + 9, y2);
        if (m.Empurrar(g, gigante) || gigante.Posicao != new Posicao(OX + 10, y2)) throw new Exception("luta: chefe foi empurrado");

        // investida: a duas casas ou três, em linha, a guerreira chega e bate mais forte
        var y3 = OY + 8;
        Limpar(OX, OX + 20, y3);
        g.Posicao = new Posicao(OX + 2, y3); g.Vida = g.VidaMaxima; g.Recarga = 0;
        var alvo = Criar(Especie.Orc, OX + 5, y3);
        alvo.Vida = 100000;
        if (!m.AvancarNaLuta(g, m.Andares[0]) || m.Investidas != 1 || g.Posicao != new Posicao(OX + 4, y3) || alvo.Vida >= 100000) throw new Exception("luta: a investida não aconteceu");
        g.Posicao = new Posicao(OX + 2, y3);
        m.AvancarNaLuta(g, m.Andares[0]);
        if (m.Investidas != 1) throw new Exception("luta: a investida não tem pausa");

        // esquiva: quem é leve desvia mais que a guerreira, e nunca pula pra lava
        int Desvios(Habitante h)
        {
            var algoz = Criar(Especie.Orc, OX + 11, OY + 11);
            var certos = 0;
            for (var i = 0; i < 2500; i++)
            {
                h.Posicao = new Posicao(OX + 10, OY + 11); h.Andar = 0;
                if (m.TentarEsquivar(algoz, h)) { certos++; if (Math.Abs(h.Posicao.X - (OX + 10)) + Math.Abs(h.Posicao.Y - (OY + 11)) != 1) throw new Exception("luta: esquiva foi longe demais"); }
            }
            m.Monstros[0].Remove(algoz);
            return certos;
        }
        for (var x = OX; x < OX + 20; x++) mapa[x, OY + 11] = mapa[x, OY + 10] = mapa[x, OY + 12] = TipoDeCelula.Grama;
        int dLeve = Desvios(leve), dGuer = Desvios(g);
        if (dLeve < 100 || dLeve <= dGuer) throw new Exception($"luta: a esquiva não favorece o leve ({dLeve} contra {dGuer})");
        foreach (var l in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) mapa[OX + 10 + l.Item1, OY + 11 + l.Item2] = TipoDeCelula.Lava;
        leve.Posicao = new Posicao(OX + 10, OY + 11);
        for (var i = 0; i < 500; i++) if (m.TentarEsquivar(Monstro.Criar(Especie.Goblin, new Posicao(OX + 11, OY + 11), 1), leve)) throw new Exception("luta: esquivou pra dentro da lava");
        for (var x = OX; x < OX + 20; x++) mapa[x, OY + 11] = mapa[x, OY + 10] = mapa[x, OY + 12] = TipoDeCelula.Grama;

        // recuo: com a vida baixa, ela se afasta e vai embora
        var inimigo = Criar(Especie.Orc, OX + 11, OY + 11);
        inimigo.Vida = 100000;
        for (var i = 0; i < 80 && m.Recuos == 0; i++)
        {
            g.Posicao = new Posicao(OX + 10, OY + 11); g.Vida = 3; g.Voltando = false; inimigo.Posicao = new Posicao(OX + 11, OY + 11);
            m.ForcarLutaParaTeste(g, inimigo);
        }
        if (m.Recuos == 0 || Math.Abs(g.Posicao.X - inimigo.Posicao.X) + Math.Abs(g.Posicao.Y - inimigo.Posicao.Y) < 2 || !g.Voltando) throw new Exception("luta: não recuou com a vida baixa");

        // o mundo segue estável: mesma semente com e sem as ações; a vila não pode ficar pior
        const int CiclosDeComparacao = 4800;
        var com = new Mundo(5); var sem = new Mundo(5) { LutaDinamica = false };
        for (var i = 0; i < CiclosDeComparacao; i++) { com.Avancar(); sem.Avancar(); }
        if (com.Investidas + com.Avancos == 0 || com.Esquivas == 0) throw new Exception($"luta: as ações não aconteceram no mundo (investidas {com.Investidas}, avanços {com.Avancos}, esquivas {com.Esquivas})");
        if (sem.Investidas + sem.Esquivas + sem.Empurroes + sem.Recuos + sem.Avancos != 0) throw new Exception("luta: desligada, ainda agiu");
        if (com.Habitantes.Count < sem.Habitantes.Count * 0.85 - 3) throw new Exception($"luta: a vila encolheu ({com.Habitantes.Count} contra {sem.Habitantes.Count})");
        if (com.Mortes > sem.Mortes * 1.25 + 10) throw new Exception($"luta: morre gente demais ({com.Mortes} contra {sem.Mortes})");
        if (com.Abates < sem.Abates * 0.8 - 5) throw new Exception($"luta: abate pouco ({com.Abates} contra {sem.Abates})");
        if (com.Efeitos.Count > 60) throw new Exception("luta: lista de efeitos sem limite");
        Console.WriteLine($"luta ok · empurrão na lava, na parede, chefe firme, investida, esquiva ({dLeve} leve contra {dGuer} guerreira em 2500), recuo · mundo com/sem: " +
            $"{com.Habitantes.Count}/{sem.Habitantes.Count} vivos, {com.Mortes}/{sem.Mortes} mortes, {com.Abates}/{sem.Abates} abates, {com.ChefesAbatidos}/{sem.ChefesAbatidos} chefes · " +
            $"investidas {com.Investidas}, avanços {com.Avancos}, esquivas {com.Esquivas}, empurrões {com.Empurroes} ({com.EmpurroesNoPerigo} no perigo), recuos {com.Recuos}");
    }
}
