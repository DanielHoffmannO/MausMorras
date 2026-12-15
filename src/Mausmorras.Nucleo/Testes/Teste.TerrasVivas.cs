using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>
    /// Terras corrompidas e sagradas: células no lugar certo, criaturas dentro do bioma, altar, espalhamento devagar e com teto
    /// (sem tocar rio, estrada, vila e cidades), devorador que limpa o chão ao cair, unicórnio que cura e não apanha, e save.
    /// </summary>
    [Prova(210, "terrasvivas")]
    private static void ProvarTerrasVivas(Mundo mundo)
    {
        var vila = mundo.Andares[0];
        var mapa = vila.Mapa;
        var cont = new Dictionary<TipoDeCelula, int>();
        var perto = 0;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
            {
                var c = mapa[x, y];
                if (c < TipoDeCelula.TerraCorrompida || c == TipoDeCelula.Veio) continue;
                cont[c] = cont.GetValueOrDefault(c) + 1;
                double vx = (x - vila.Chegada.X) / 210.0, vy = (y - vila.Chegada.Y) / 150.0;
                if (vx * vx + vy * vy < 1 || mundo.Cidades.Any(k => ((x - k.X) / 38.0) * ((x - k.X) / 38.0) + ((y - k.Y) / 27.0) * ((y - k.Y) / 27.0) < 1)) perto++;
            }
        foreach (var (tipo, minimo) in new[] { (TipoDeCelula.TerraCorrompida, 2000), (TipoDeCelula.ArvoreRetorcida, 200), (TipoDeCelula.Espinhos, 50), (TipoDeCelula.ChaoSagrado, 2000), (TipoDeCelula.CristalSagrado, 20), (TipoDeCelula.FlorBrilhante, 200) })
            if (cont.GetValueOrDefault(tipo) < minimo) throw new Exception($"terras vivas: {tipo} tem {cont.GetValueOrDefault(tipo)} células (mínimo {minimo})");
        if (perto > 0) throw new Exception($"terras vivas: {perto} células em cima da vila ou de cidades");
        foreach (var t in new[] { TipoDeCelula.ArvoreRetorcida, TipoDeCelula.Espinhos, TipoDeCelula.CristalSagrado })
            for (var x = 0; x < mapa.Largura; x += 3)
                for (var y = 0; y < mapa.Altura; y += 3)
                    if (mapa[x, y] == t && mapa.EhCaminhavel(x, y)) throw new Exception($"terras vivas: {t} deveria bloquear");

        // o altar das terras sagradas existe, cercado de chão sagrado
        var altares = 0;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa[x, y] == TipoDeCelula.Altar && Mundo.ChaoDoBioma(Bioma.Sagrado, mapa[x + 1, y]) && Mundo.ChaoDoBioma(Bioma.Sagrado, mapa[x - 1, y]))
                    altares++;
        if (altares < 1) throw new Exception("terras vivas: sem altar nas terras sagradas");

        // as criaturas existem e estão no chão do seu bioma
        var devoradores = mundo.Monstros[0].Where(m => m.Especie == Especie.Devorador).ToList();
        var unicornios = mundo.Monstros[0].Where(m => m.Especie == Especie.Unicornio).ToList();
        if (devoradores.Count < 3 || unicornios.Count < 2) throw new Exception($"terras vivas: poucas criaturas (devoradores {devoradores.Count}, unicórnios {unicornios.Count})");
        if (devoradores.Any(m => !Mundo.ChaoDoBioma(Bioma.Corrompido, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception("terras vivas: um devorador saiu das terras corrompidas");
        if (unicornios.Any(m => !Mundo.ChaoDoBioma(Bioma.Sagrado, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception("terras vivas: um unicórnio saiu das terras sagradas");

        int Doentes() { var n = 0; foreach (var c in mapa.Celulas) if (c is TipoDeCelula.TerraCorrompida or TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos) n++; return n; }
        int Preservados() { var n = 0; foreach (var c in mapa.Celulas) if (c is TipoDeCelula.Agua or TipoDeCelula.Ponte or TipoDeCelula.Estrada or TipoDeCelula.Mina or TipoDeCelula.Casa or TipoDeCelula.Duna or TipoDeCelula.MataDensa) n++; return n; }

        // devagar: num dia a corrupção ganha poucas células (no máximo uma a cada 40 ciclos)
        var antesDoDia = Doentes();
        for (var i = 0; i < 400; i++) mundo.Avancar();
        if (Doentes() - antesDoDia > 11) throw new Exception($"terras vivas: a corrupção correu ({Doentes() - antesDoDia} células em 400 ciclos)");

        // uma tentativa muda no máximo uma célula, e só uma célula natural colada na corrupção
        var antes = (Celulas: (TipoDeCelula[])mapa.Celulas.Clone(), Doentes: Doentes(), Preservados: Preservados(), Espalhada: mundo.CorrupcaoEspalhada);
        if (!mundo.EspalharCorrupcao(4000)) throw new Exception("terras vivas: a corrupção não conseguiu se espalhar");
        var mudou = Enumerable.Range(0, mapa.Celulas.Length).Where(i => mapa.Celulas[i] != antes.Celulas[i]).ToList();
        if (mudou.Count != 1 || Doentes() != antes.Doentes + 1 || mundo.CorrupcaoEspalhada != antes.Espalhada + 1) throw new Exception($"terras vivas: o espalhamento mudou {mudou.Count} células");

        // com teto: martelando o espalhamento a área para de crescer, e rio, estrada, casas e outros biomas ficam como estão
        var antesDoTeto = Doentes();
        var tomadas = 0;
        for (var i = 0; i < 3000 && mundo.EspalharCorrupcao(4000); i++) tomadas++;
        if (tomadas > 1500 || mundo.CorrupcaoEspalhada > 1500 || Doentes() - antesDoTeto != tomadas) throw new Exception($"terras vivas: o teto falhou ({tomadas} células tomadas, contador {mundo.CorrupcaoEspalhada})");
        if (mundo.EspalharCorrupcao(4000)) throw new Exception("terras vivas: a corrupção passou do teto");
        if (Preservados() != antes.Preservados) throw new Exception("terras vivas: a corrupção comeu rio, estrada, casa ou outro bioma");
        for (var x = 0; x < mapa.Largura; x += 2)
            for (var y = 0; y < mapa.Altura; y += 2)
            {
                double vx = (x - vila.Chegada.X) / 210.0, vy = (y - vila.Chegada.Y) / 150.0;
                if (vx * vx + vy * vy < 1 && mapa[x, y] is TipoDeCelula.TerraCorrompida or TipoDeCelula.ArvoreRetorcida or TipoDeCelula.Espinhos) throw new Exception("terras vivas: a corrupção chegou na vila");
            }

        // o devorador que cai limpa o chão em volta e devolve folga ao teto
        var doente = Enumerable.Range(0, mapa.Largura).SelectMany(x => Enumerable.Range(0, mapa.Altura).Select(y => new Posicao(x, y)))
            .First(p => mapa[p.X, p.Y] == TipoDeCelula.TerraCorrompida && mapa.EhCaminhavel(p) && mapa[p.X + 1, p.Y] == TipoDeCelula.TerraCorrompida);
        var gente = mundo.Habitantes.First(h => !h.Crianca);
        var (andar0, pos0, nivel0, vida0) = (gente.Andar, gente.Posicao, gente.Nivel, gente.Vida);
        var antesDaLimpeza = (Doentes(), mundo.CorrupcaoEspalhada);
        var bicho = Monstro.Criar(Especie.Devorador, doente, 1);
        mundo.Monstros[0].Add(bicho);
        gente.Andar = 0; gente.Posicao = doente; gente.Nivel = 30; gente.Vida = 100000;
        for (var i = 0; i < 20 && mundo.Monstros[0].Contains(bicho); i++) mundo.MatarParaTeste(gente, bicho);
        if (mundo.Monstros[0].Contains(bicho)) throw new Exception("terras vivas: o devorador não morreu");
        if (Doentes() >= antesDaLimpeza.Item1 || mundo.CorrupcaoEspalhada > antesDaLimpeza.Item2) throw new Exception("terras vivas: o devorador não limpou o chão");

        // o unicórnio cura quem passa perto e não leva golpe de ninguém
        var u = unicornios[0];
        gente.Andar = 0; gente.Posicao = u.Posicao; gente.Vida = 1;
        u.Alerta = 0;
        if (!mundo.Abencoar(u, gente) || gente.Vida != gente.VidaMaxima) throw new Exception("terras vivas: o unicórnio não curou");
        if (mundo.Abencoar(u, gente)) throw new Exception("terras vivas: o unicórnio abençoou duas vezes seguidas");
        mundo.IndexarMonstros();
        if (mundo.MonstroAoLado(gente) is { Especie: Especie.Unicornio }) throw new Exception("terras vivas: a gente luta com o unicórnio");
        (gente.Andar, gente.Posicao, gente.Nivel, gente.Vida) = (andar0, pos0, nivel0, Math.Min(vida0, gente.VidaMaxima));
        for (var i = 0; i < 200; i++) mundo.Avancar();
        if (mundo.Monstros[0].Where(m => m.Especie == Especie.Unicornio).Any(m => !Mundo.ChaoDoBioma(Bioma.Sagrado, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception("terras vivas: um unicórnio saiu do chão sagrado");
        if (mundo.Monstros[0].Where(m => m.Especie == Especie.Devorador).Any(m => !Mundo.ChaoDoBioma(Bioma.Corrompido, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception("terras vivas: um devorador saiu do chão corrompido");

        // save ida e volta, e save antigo sem o contador
        var dados = mundo.Salvar();
        var de = Mundo.Carregar(dados, 11);
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("terras vivas: o save não volta igual");
        if (de.CorrupcaoEspalhada != mundo.CorrupcaoEspalhada || de.Monstros[0].Count(m => m.Especie == Especie.Unicornio) != mundo.Monstros[0].Count(m => m.Especie == Especie.Unicornio))
            throw new Exception("terras vivas: a corrupção ou os unicórnios não voltaram do save");
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        no.Remove("CorrupcaoEspalhada"); SemModulo(no, "corrupcao");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 12);
        for (var i = 0; i < 100; i++) velho.Avancar();
        Console.WriteLine($"terras vivas ok · corrompido {cont[TipoDeCelula.TerraCorrompida]} retorcida {cont[TipoDeCelula.ArvoreRetorcida]} espinhos {cont[TipoDeCelula.Espinhos]} · sagrado {cont[TipoDeCelula.ChaoSagrado]} cristal {cont[TipoDeCelula.CristalSagrado]} flor {cont[TipoDeCelula.FlorBrilhante]} · {altares} altar · devoradores {devoradores.Count} unicórnios {unicornios.Count} dentro do bioma · espalhou {tomadas + 1} células até o teto · devorador limpa o chão · unicórnio cura · save ida e volta");
    }
}
