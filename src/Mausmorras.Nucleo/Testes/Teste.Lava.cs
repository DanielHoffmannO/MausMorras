using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>O Vulcão (Masmorra E): andares, células de lava, bichos, chefe, dano da lava, expedição e save antigo.</summary>
    [Prova(100, "lava")]
    private static void ProvarLava(Mundo mundo)
    {
        var andares = mundo.Andares.Where(a => a.Masmorra == Mundo.MasmorraDaLava).ToList();
        if (andares.Count != 3 || andares[0].Nome != "E1" || andares[2].Nome != "E3") throw new Exception("lava: faltam os andares E1 a E3");
        if (!mundo.LavaAlcancavel()) throw new Exception("lava: a boca do vulcão não é alcançável da praça");
        if (mundo.Andares[0].Mapa[mundo.BocaDaLava!.Value.X, mundo.BocaDaLava.Value.Y] != TipoDeCelula.EntradaMasmorra) throw new Exception("lava: sem entrada na vila");
        if (mundo.BocaDaLava == mundo.BocaDoGelo) throw new Exception("lava: a boca é a mesma do gelo");

        int Contar(Mausmorras.Nucleo.Mapa.MapaDaMasmorra m, TipoDeCelula t) => Enumerable.Range(0, m.Largura).Sum(x => Enumerable.Range(0, m.Altura).Count(y => m[x, y] == t));
        var e1 = andares[0].Mapa;
        if (Contar(e1, TipoDeCelula.Cinzas) < 500 || Contar(e1, TipoDeCelula.Lava) < 8 || Contar(e1, TipoDeCelula.Basalto) < 200) throw new Exception("lava: o visual do vulcão não foi aplicado");
        var todas = Enumerable.Range(0, e1.Largura).SelectMany(x => Enumerable.Range(0, e1.Altura).Select(y => new Posicao(x, y))).ToList();
        if (e1.EhCaminhavel(todas.First(p => e1[p.X, p.Y] == TipoDeCelula.Basalto))) throw new Exception("lava: basalto deveria bloquear");
        var poca = todas.First(p => e1[p.X, p.Y] == TipoDeCelula.Lava);
        if (!e1.EhCaminhavel(poca)) throw new Exception("lava: lava deveria ser pisável (e queimar)");

        // quem pisa na lava se fere
        var h = mundo.Habitantes.First(x => !x.Crianca);
        var vida = h.Vida;
        mundo.QueimarNaLava(h);
        if (h.Vida >= vida || h.Ferimento != "na lava") throw new Exception("lava: pisar na lava não feriu");
        h.Vida = h.VidaMaxima;

        var bichos = andares.SelectMany(a => mundo.Monstros[a.Indice]).ToList();
        if (!bichos.Any(m => m.Especie == Especie.Diabrete) || !bichos.Any(m => m.Especie == Especie.Salamandra) || !bichos.Any(m => m.Especie == Especie.Golem)) throw new Exception("lava: faltam bichos próprios");
        if (mundo.Monstros[andares[2].Indice].Count(m => m.Especie == Especie.Tita) != 1) throw new Exception("lava: o Titã não está no fundo");
        if (mundo.Monstros.Where((_, n) => mundo.Andares[n].Masmorra != Mundo.MasmorraDaLava).Any(l => l.Any(m => m.Especie is Especie.Diabrete or Especie.Salamandra or Especie.Golem or Especie.Tita))) throw new Exception("lava: bicho do vulcão fora dele");

        // expedição escolhida pelo jogador marcha até o fundo do vulcão
        foreach (var g in mundo.Habitantes.Where(x => x.Oficio == Oficio.Guerreira && !x.Crianca).Take(14)) { g.Nivel = 40; g.Vida = g.VidaMaxima; g.Voltando = false; g.Expedicao = false; g.Fome = 0; g.Carga = 0; g.Andar = 0; g.Posicao = mundo.Andares[0].Chegada; } // descansadas, na praça (a prova do gelo as deixou voltando e com fome)
        foreach (var g in mundo.Habitantes.Where(x => x.Expedicao).ToList()) { g.Expedicao = false; g.Voltando = true; }
        mundo.MandarExpedicao(andares[2].Indice);
        if (!mundo.Habitantes.Any(x => x.Expedicao && x.AndarDaExpedicao == andares[2].Indice)) throw new Exception("lava: a expedição contra o Titã não saiu");
        var chegou = false;
        for (var i = 0; i < 8000 && !chegou; i++)
        {
            // a lava e os bichos desgastam: o teste é do caminho, então a tropa é mantida inteira e alimentada no meio da marcha
            if (i % 5 == 0)
                foreach (var x in mundo.Habitantes.Where(x => x.Expedicao)) { x.Vida = x.VidaMaxima; x.Fome = 0; x.Carga = 0; }
            mundo.Avancar();
            chegou = mundo.Habitantes.Any(x => x.Expedicao && x.Andar == andares[2].Indice);
        }
        if (!chegou) throw new Exception("lava: a expedição não chegou ao fundo do vulcão (em expedição: " + mundo.Habitantes.Count(x => x.Expedicao) + ", andares " + string.Join(",", mundo.Habitantes.Where(x => x.Expedicao).Select(x => x.Andar).Distinct()) + ", chefe no fundo " + andares[2].TemChefe + ", crônica: " + string.Join(" | ", mundo.Cronica.Reverse().Take(4)) + ")");
        mundo.ChamarDeVolta();

        // save antigo: sem o vulcão (os 3 últimos andares), ele é aberto ao carregar
        var base0 = new Mundo(7);
        var no = System.Text.Json.Nodes.JsonNode.Parse(base0.Salvar())!;
        var lista = no["Andares"]!.AsArray();
        var boca = base0.BocaDaLava!.Value;
        foreach (var chave in new[] { "Andares", "Monstros", "Acampamentos" })
            for (var k = 0; k < 3; k++) no[chave]!.AsArray().RemoveAt(no[chave]!.AsArray().Count - 1);
        var descidas = lista[0]!["Descidas"]!.AsArray();
        for (var k = descidas.Count - 1; k >= 0; k--)
            if (descidas[k]!["Posicao"]!["X"]!.GetValue<int>() == boca.X && descidas[k]!["Posicao"]!["Y"]!.GetValue<int>() == boca.Y) descidas.RemoveAt(k);
        var celulas = Convert.FromBase64String(lista[0]!["Celulas"]!.GetValue<string>());
        celulas[boca.Y * Mundo.LarguraPadrao + boca.X] = (byte)TipoDeCelula.Grama;
        lista[0]!["Celulas"] = Convert.ToBase64String(celulas);
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 3);
        if (velho.Andares.Count(a => a.Masmorra == Mundo.MasmorraDaLava) != 3) throw new Exception("lava: save antigo não ganhou o vulcão");
        if (!velho.LavaAlcancavel() || !velho.GeloAlcancavel()) throw new Exception("lava: save antigo ficou com uma boca inalcançável");
        if (velho.Monstros.Count != velho.Andares.Count) throw new Exception("lava: save antigo com monstros desalinhados");
        for (var i = 0; i < 200; i++) velho.Avancar();
        var de = Mundo.Carregar(velho.Salvar(), 4);
        if (de.Andares.Count != velho.Andares.Count || !de.Salvar().AsSpan().SequenceEqual(velho.Salvar())) throw new Exception("lava: o save com o vulcão não volta igual");
        Console.WriteLine($"lava ok · boca em {mundo.BocaDaLava} · {bichos.Count} bichos · expedição chegou ao fundo · save antigo ganhou o vulcão");
    }
}
