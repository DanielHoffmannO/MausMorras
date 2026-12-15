using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Gruta gelada: andares, células novas, bichos e chefe próprios, expedição até o fundo, e save antigo sem ela.</summary>
    [Prova(70, "gelo")]
    private static void ProvarGelo(Mundo mundo)
    {
        var andares = mundo.Andares.Where(a => a.Masmorra == Mundo.MasmorraDoGelo).ToList();
        if (andares.Count != 3 || andares[0].Nome != "D1" || andares[2].Nome != "D3") throw new Exception("gelo: faltam os andares D1 a D3");
        if (!mundo.GeloAlcancavel()) throw new Exception("gelo: a boca da gruta não é alcançável da praça");
        if (mundo.Andares[0].Mapa[mundo.BocaDoGelo!.Value.X, mundo.BocaDoGelo.Value.Y] != TipoDeCelula.EntradaMasmorra) throw new Exception("gelo: sem entrada na vila");

        int Contar(Mausmorras.Nucleo.Mapa.MapaDaMasmorra m, TipoDeCelula t) => Enumerable.Range(0, m.Largura).Sum(x => Enumerable.Range(0, m.Altura).Count(y => m[x, y] == t));
        var d1 = andares[0].Mapa;
        if (Contar(d1, TipoDeCelula.Gelo) < 500 || Contar(d1, TipoDeCelula.Neve) < 20 || Contar(d1, TipoDeCelula.Geleira) < 200) throw new Exception("gelo: o visual da gruta não foi aplicado");
        if (d1.EhCaminhavel(Enumerable.Range(0, d1.Largura).SelectMany(x => Enumerable.Range(0, d1.Altura).Select(y => new Posicao(x, y))).First(p => d1[p.X, p.Y] == TipoDeCelula.Geleira))) throw new Exception("gelo: geleira deveria bloquear");

        var bichos = andares.SelectMany(a => mundo.Monstros[a.Indice]).ToList();
        if (!bichos.Any(m => m.Especie == Especie.Morcego) || !bichos.Any(m => m.Especie == Especie.LoboGelado) || !bichos.Any(m => m.Especie == Especie.Yeti)) throw new Exception("gelo: faltam bichos próprios");
        if (mundo.Monstros[andares[2].Indice].Count(m => m.Especie == Especie.Colosso) > 1) throw new Exception("gelo: mais de um Colosso no fundo"); // pode ter caído numa expedição antes: outro se forma com o tempo
        if (mundo.Monstros.Where((_, n) => mundo.Andares[n].Masmorra != Mundo.MasmorraDoGelo).Any(l => l.Any(m => m.Especie is Especie.Morcego or Especie.Yeti or Especie.Colosso))) throw new Exception("gelo: bicho do gelo fora da gruta");

        // expedição escolhida pelo jogador marcha até o fundo da gruta
        foreach (var h in mundo.Habitantes.Where(x => x.Oficio == Oficio.Guerreira && !x.Crianca).Take(14)) { h.Nivel = 40; h.Vida = h.VidaMaxima; }
        foreach (var h in mundo.Habitantes.Where(x => x.Expedicao).ToList()) { h.Expedicao = false; h.Voltando = true; }
        mundo.MandarExpedicao(andares[2].Indice);
        var chegou = false;
        for (var i = 0; i < 12000 && !chegou; i++)
        {
            mundo.Avancar();
            // um evento ou uma invasão pode ter desfeito a expedição no meio do caminho: cura os fortes e manda de novo
            if (i % 600 == 599 && !mundo.Habitantes.Any(x => x.Expedicao))
            {
                foreach (var h in mundo.Habitantes.Where(x => x.Oficio == Oficio.Guerreira && !x.Crianca).Take(14)) { h.Nivel = Math.Max(h.Nivel, 40); h.Vida = h.VidaMaxima; h.Voltando = false; }
                mundo.MandarExpedicao(andares[2].Indice);
            }
            chegou = mundo.Habitantes.Any(x => x.Expedicao && x.Andar == andares[2].Indice);
        }
        if (!chegou) throw new Exception("gelo: a expedição não chegou ao fundo da gruta");
        mundo.ChamarDeVolta();

        // save antigo: sem a gruta, ela é aberta ao carregar
        var base0 = new Mundo(7);
        var no = System.Text.Json.Nodes.JsonNode.Parse(base0.Salvar())!;
        var lista = no["Andares"]!.AsArray();
        var boca = base0.BocaDoGelo!.Value;
        foreach (var chave in new[] { "Andares", "Monstros", "Acampamentos" })
            for (var k = 0; k < 6; k++) no[chave]!.AsArray().RemoveAt(no[chave]!.AsArray().Count - 1);
        var descidas = lista[0]!["Descidas"]!.AsArray();
        for (var k = descidas.Count - 1; k >= 0; k--)
            if (descidas[k]!["Posicao"]!["X"]!.GetValue<int>() == boca.X && descidas[k]!["Posicao"]!["Y"]!.GetValue<int>() == boca.Y) descidas.RemoveAt(k);
        var bocaLava = base0.BocaDaLava!.Value; // o vulcão também sai (os 3 últimos andares a mais)
        for (var k = descidas.Count - 1; k >= 0; k--)
            if (descidas[k]!["Posicao"]!["X"]!.GetValue<int>() == bocaLava.X && descidas[k]!["Posicao"]!["Y"]!.GetValue<int>() == bocaLava.Y) descidas.RemoveAt(k);
        var celulas = Convert.FromBase64String(lista[0]!["Celulas"]!.GetValue<string>());
        celulas[bocaLava.Y * Mundo.LarguraPadrao + bocaLava.X] = (byte)TipoDeCelula.Grama;
        celulas[boca.Y * Mundo.LarguraPadrao + boca.X] = (byte)TipoDeCelula.Grama;
        lista[0]!["Celulas"] = Convert.ToBase64String(celulas);
        if (Contar(base0.Andares.First(a => a.Masmorra == Mundo.MasmorraDoGelo).Mapa, TipoDeCelula.Cogumelo) != 0) throw new Exception("gelo: cogumelo na gruta nova");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 3);
        if (velho.Andares.Count(a => a.Masmorra == Mundo.MasmorraDoGelo) != 3) throw new Exception("gelo: save antigo não ganhou a gruta");
        if (!velho.GeloAlcancavel()) throw new Exception("gelo: save antigo ficou com a gruta inalcançável");
        if (velho.Monstros.Count != velho.Andares.Count) throw new Exception("gelo: save antigo com monstros desalinhados");
        for (var i = 0; i < 200; i++) velho.Avancar();
        // e a gruta sobrevive ao ciclo de salvar e carregar
        var de = Mundo.Carregar(velho.Salvar(), 4);
        if (de.Andares.Count != velho.Andares.Count || !de.Salvar().AsSpan().SequenceEqual(velho.Salvar())) throw new Exception("gelo: o save com a gruta não volta igual");
        Console.WriteLine($"gelo ok · boca em {mundo.BocaDoGelo} · {bichos.Count} bichos · expedição chegou ao fundo · save antigo ganhou a gruta");
    }
}
