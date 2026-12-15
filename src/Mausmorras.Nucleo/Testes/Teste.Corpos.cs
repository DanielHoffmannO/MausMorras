using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Monstros grandes da mata: tamanho por espécie, corpo todo conta, anda sem travar, save compatível.</summary>
    [Prova(160, "corpos")]
    private static void ProvarCorpos()
    {
        var m = new Mundo(31);
        var vila = m.Andares[0];
        var mapa = vila.Mapa;
        m.Cidades.Clear();
        m.ForcarClima(0);
        // um campo de grama longe da praça, pra os bichos da mata poderem andar à vontade
        const int C = 40;
        int OX = -1, OY = -1;
        for (var x = 20; x + C < mapa.Largura - 20 && OX < 0; x += 20)
            for (var y = 20; y + C < mapa.Altura - 20 && OX < 0; y += 20)
                if (Math.Abs(x - vila.Chegada.X) > 150 || Math.Abs(y - vila.Chegada.Y) > 100) { OX = x; OY = y; }
        if (OX < 0) throw new Exception("corpos: sem lugar longe da vila pro teste");
        for (var x = OX - 6; x < OX + C + 6; x++) for (var y = OY - 6; y < OY + C + 6; y++) mapa[x, y] = TipoDeCelula.Grama;
        var centro = new Posicao(OX + C / 2, OY + C / 2);
        foreach (var h in m.Habitantes) { h.Andar = 0; h.Posicao = vila.Chegada; }

        // 1) o tamanho segue a espécie e o corpo ocupa exatamente lado x lado células
        var esperado = new (Especie, int)[] { (Especie.Rato, 1), (Especie.Lobo, 1), (Especie.Orc, 1), (Especie.Troll, 2), (Especie.Ogro, 2), (Especie.Gigante, 3), (Especie.Wyvern, 3), (Especie.Dragao, 4) };
        foreach (var (especie, lado) in esperado)
        {
            var b = Monstro.Criar(especie, centro, 1);
            m.Encorpar(b, 0);
            var celulas = Enumerable.Range(centro.X - 6, 14).SelectMany(x => Enumerable.Range(centro.Y - 6, 14).Select(y => new Posicao(x, y))).Count(b.Ocupa);
            if (b.Lado != lado || celulas != lado * lado) throw new Exception($"corpos: {especie} devia ter {lado}x{lado} e ocupa {celulas} células (lado {b.Lado})");
            var dentro = Enumerable.Range(0, lado).SelectMany(dx => Enumerable.Range(0, lado).Select(dy => centro + new Posicao(dx, dy)));
            if (dentro.Any(p => b.DistanciaAte(p) != 0) || b.DistanciaAte(centro + new Posicao(lado + 2, 0)) != 3) throw new Exception($"corpos: distância ao corpo de {especie} errada");
        }
        var nasMasmorras = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(nasMasmorras, 1);
        if (nasMasmorras.Lado != 1) throw new Exception("corpos: monstro de masmorra não pode crescer");

        // 2) nunca fora do mapa nem em cima de parede: na borda do mapa e com uma pedra no meio do corpo
        var canto = Monstro.Criar(Especie.Gigante, new Posicao(mapa.Largura - 1, mapa.Altura - 1), 1);
        m.Encorpar(canto, 0);
        if (canto.Lado > 1 && !m.Cabe(vila, canto.Posicao, canto.Lado)) throw new Exception("corpos: gigante de canto ficou fora do mapa ou em parede");
        mapa[centro.X + 1, centro.Y + 1] = TipoDeCelula.Pedra;
        var torto = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(torto, 0);
        if (torto.Lado > 1 && !m.Cabe(vila, torto.Posicao, torto.Lado)) throw new Exception("corpos: gigante nasceu em cima de pedra");
        mapa[centro.X + 1, centro.Y + 1] = TipoDeCelula.Grama;

        // 3) acertar qualquer célula do corpo conta (e só o corpo e a volta dele)
        var g = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(g, 0);
        g.Vida = 100000;
        m.Monstros[0].Clear();
        m.Monstros[0].Add(g);
        var guerreira = m.Habitantes.First(h => !h.Crianca);
        guerreira.Andar = 0;
        var tocados = 0;
        for (var x = centro.X - 3; x <= centro.X + 5; x++)
            for (var y = centro.Y - 3; y <= centro.Y + 5; y++)
            {
                guerreira.Posicao = new Posicao(x, y);
                m.IndexarMonstros();
                var achou = m.MonstroAoLado(guerreira);
                var perto = g.DistanciaAte(guerreira.Posicao) <= 1;
                if (perto && achou != g) throw new Exception($"corpos: a célula {x},{y} do corpo (ou ao lado dele) não conta como alvo");
                if (!perto && achou is not null) throw new Exception($"corpos: a célula {x},{y} longe do corpo conta como alvo");
                if (perto) tocados++;
            }
        if (tocados != 21) throw new Exception($"corpos: o alcance do gigante cobre {tocados} células, devia cobrir 21 (3x3 e a volta)");
        // o golpe em qualquer célula tira vida e a morte tira o corpo todo do mapa
        foreach (var alvo in new[] { centro, centro + new Posicao(2, 2), centro + new Posicao(3, 1) })
        {
            guerreira.Posicao = alvo; m.IndexarMonstros();
            var antes = g.Vida;
            m.Lutar(guerreira, m.MonstroAoLado(guerreira)!);
            if (g.Vida >= antes) throw new Exception("corpos: o golpe numa célula do corpo não tirou vida");
        }
        g.Vida = 1; guerreira.Posicao = centro + new Posicao(2, 2); m.IndexarMonstros();
        m.Lutar(guerreira, m.MonstroAoLado(guerreira)!);
        m.IndexarMonstros();
        if (m.Monstros[0].Contains(g) || m.MonstroAoLado(guerreira) is not null) throw new Exception("corpos: o gigante morto continuou no mapa");

        // 4) ataca e persegue pela borda do corpo
        var ogro = Monstro.Criar(Especie.Ogro, centro, 1);
        m.Encorpar(ogro, 0);
        ogro.Vida = 100000;
        m.Monstros[0].Add(ogro);
        guerreira.Vida = 100000;
        guerreira.Posicao = centro + new Posicao(7, 1); // a 6 passos da borda do corpo 2x2
        var alcancou = false;
        for (var i = 0; i < 80 && !alcancou; i++) { m.MoverMonstros(0); alcancou = ogro.DistanciaAte(guerreira.Posicao) <= 1; }
        if (!alcancou) throw new Exception("corpos: o ogro não chegou até a presa");
        guerreira.Ferimento = "";
        for (var i = 0; i < 200 && guerreira.Vida == 100000; i++) m.MoverMonstros(0);
        if (guerreira.Vida == 100000) throw new Exception("corpos: o ogro encostado na presa nunca atacou");
        m.Monstros[0].Clear();

        // 5) anda sem travar: gigante e troll vagam muitos ciclos sempre inteiros em chão livre
        var vaga = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(vaga, 0);
        vaga.Vida = 100000;
        var troll = Monstro.Criar(Especie.Troll, centro + new Posicao(10, 10), 1);
        m.Encorpar(troll, 0);
        troll.Vida = 100000;
        m.Monstros[0].Add(vaga); m.Monstros[0].Add(troll);
        guerreira.Posicao = vila.Chegada;
        var lugares = new HashSet<Posicao>();
        for (var i = 0; i < 600; i++)
        {
            m.Avancar();
            foreach (var b in new[] { vaga, troll })
                if (m.Monstros[0].Contains(b) && b.Lado > 1 && !m.Cabe(vila, b.Posicao, b.Lado))
                    throw new Exception($"corpos: o corpo de {b.Especie} invadiu parede ou saiu do mapa em {b.Posicao.X},{b.Posicao.Y}");
            if (m.Monstros[0].Contains(vaga)) lugares.Add(vaga.Posicao);
        }
        if (!m.Monstros[0].Contains(vaga) || vaga.Lado != 3) throw new Exception("corpos: o gigante sumiu ou encolheu");
        if (lugares.Count < 8) throw new Exception($"corpos: o gigante quase não saiu do lugar ({lugares.Count} posições em 600 ciclos)");

        // 6) save: o corpo não vai no arquivo, volta pela espécie; save antigo (corpo torto) se acomoda
        m.Monstros[0].Clear();
        var salvo = Monstro.Criar(Especie.Gigante, centro, 1);
        m.Encorpar(salvo, 0);
        m.Monstros[0].Add(salvo);
        var dados = m.Salvar();
        if (System.Text.Encoding.UTF8.GetString(dados).Contains("\"Lado\"")) throw new Exception("corpos: o corpo foi parar no arquivo do save");
        var de = Mundo.Carregar(dados, 5);
        if (de.Monstros[0].Count(x => x.Especie == Especie.Gigante && x.Lado == 3) != 1) throw new Exception("corpos: o gigante não voltou 3x3 do save");
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("corpos: o save com monstro grande não volta igual");
        mapa[centro.X + 1, centro.Y + 1] = TipoDeCelula.Pedra; // mundo mudou entre o save e a carga
        var de2 = Mundo.Carregar(m.Salvar(), 5);
        foreach (var b in de2.Monstros[0]) if (b.Lado > 1 && !de2.Cabe(de2.Andares[0], b.Posicao, b.Lado)) throw new Exception("corpos: monstro carregado em cima de parede");
        for (var i = 0; i < 200; i++) de2.Avancar();
        Console.WriteLine($"corpos ok · 2x2 ogro/troll, 3x3 gigante/wyvern, 4x4 dragão · {tocados} células de alcance no gigante · {lugares.Count} posições em 600 ciclos · save ida e volta");
    }
}
