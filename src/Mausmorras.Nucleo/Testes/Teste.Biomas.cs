using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Os quatro biomas: células, longe da vila, criaturas que não saem do bioma, saque e crônica, excursão ao tesouro e save.</summary>
    [Prova(200, "biomas")]
    private static void ProvarBiomas(Mundo mundo)
    {
        var vila = mundo.Andares[0];
        var mapa = vila.Mapa;
        var cont = new Dictionary<TipoDeCelula, int>();
        var perto = 0;
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
            {
                var c = mapa[x, y];
                if (c < TipoDeCelula.Duna || c == TipoDeCelula.Veio) continue;
                cont[c] = cont.GetValueOrDefault(c) + 1;
                double vx = (x - vila.Chegada.X) / 210.0, vy = (y - vila.Chegada.Y) / 150.0;
                if (vx * vx + vy * vy < 1) perto++;
            }
        foreach (var (tipo, minimo) in new[] { (TipoDeCelula.Duna, 3000), (TipoDeCelula.Cacto, 100), (TipoDeCelula.Oasis, 20), (TipoDeCelula.MataDensa, 3000), (TipoDeCelula.Cipo, 1000), (TipoDeCelula.Lama, 300), (TipoDeCelula.Micelio, 2000), (TipoDeCelula.CogumeloGigante, 500), (TipoDeCelula.Tundra, 3000), (TipoDeCelula.Pinheiro, 500) })
            if (cont.GetValueOrDefault(tipo) < minimo) throw new Exception($"biomas: {tipo} tem {cont.GetValueOrDefault(tipo)} células (mínimo {minimo})");
        if (perto > 0) throw new Exception($"biomas: {perto} células de bioma em cima da vila");
        if (mapa.EhCaminhavel(vila.Chegada.X, vila.Chegada.Y) == false) throw new Exception("biomas: a praça ficou trancada");
        foreach (var t in new[] { TipoDeCelula.Cacto, TipoDeCelula.MataDensa, TipoDeCelula.CogumeloGigante, TipoDeCelula.Pinheiro })
            for (var x = 0; x < mapa.Largura; x += 7)
                for (var y = 0; y < mapa.Altura; y += 5)
                    if (mapa[x, y] == t && mapa.EhCaminhavel(x, y)) throw new Exception($"biomas: {t} deveria bloquear");

        // o que já existia continua: rio, ponte, estrada, minas, cidades alcançáveis
        var tem = new Dictionary<TipoDeCelula, int>();
        for (var x = 0; x < mapa.Largura; x++)
            for (var y = 0; y < mapa.Altura; y++)
                if (mapa[x, y] is TipoDeCelula.Agua or TipoDeCelula.Ponte or TipoDeCelula.Estrada or TipoDeCelula.Mina or TipoDeCelula.Pedra)
                    tem[mapa[x, y]] = tem.GetValueOrDefault(mapa[x, y]) + 1;
        if (tem.GetValueOrDefault(TipoDeCelula.Agua) < 2000 || tem.GetValueOrDefault(TipoDeCelula.Ponte) < 4 || tem.GetValueOrDefault(TipoDeCelula.Estrada) < 500 || mundo.Minas == 0) throw new Exception("biomas: rio, ponte, estrada ou mina sumiram");

        // as criaturas existem e estão no chão do seu bioma (depois de milhares de ciclos)
        var escorpioes = mundo.Monstros[0].Where(m => m.Especie == Especie.Escorpiao).ToList();
        var aranhas = mundo.Monstros[0].Where(m => m.Especie == Especie.AranhaGigante).ToList();
        var esporos = mundo.Monstros[0].Where(m => m.Especie == Especie.Esporo).ToList();
        var ursos = mundo.Monstros[0].Where(m => m.Especie == Especie.UrsoPolar).ToList();
        if (escorpioes.Count < 4 || aranhas.Count < 4 || esporos.Count < 4 || ursos.Count < 3) throw new Exception($"biomas: poucas criaturas (escorpiões {escorpioes.Count}, aranhas {aranhas.Count}, esporos {esporos.Count}, ursos {ursos.Count})");
        foreach (var (lista, bioma) in new[] { (escorpioes, Bioma.Deserto), (aranhas, Bioma.Selva), (esporos, Bioma.Cogumelos), (ursos, Bioma.Tundra) })
            if (lista.Any(m => !Mundo.ChaoDoBioma(bioma, mapa[m.Posicao.X, m.Posicao.Y]))) throw new Exception($"biomas: uma criatura saiu do bioma {bioma}");

        // saque e crônica: abatendo uma série de bichos, a notícia aparece e o tesouro cresce
        var gente = mundo.Habitantes.First(h => !h.Crianca && h.Id % 4 != 0);
        var (andarAntes, posAntes, nivelAntes, vidaAntes, cargaAntes) = (gente.Andar, gente.Posicao, gente.Nivel, gente.Vida, gente.Carga);
        foreach (var (especie, bioma, frase) in new[] { (Especie.Escorpiao, Bioma.Deserto, "abate um escorpião do deserto no deserto"), (Especie.AranhaGigante, Bioma.Selva, "abate uma aranha gigante na selva"), (Especie.Esporo, Bioma.Cogumelos, "abate um esporo-monstro no campo de cogumelos"), (Especie.UrsoPolar, Bioma.Tundra, "abate um urso polar na tundra"), (Especie.Devorador, Bioma.Corrompido, "abate um devorador nas terras corrompidas") })
        {
            var onde = Enumerable.Range(0, mapa.Largura).SelectMany(x => Enumerable.Range(0, mapa.Altura).Select(y => new Posicao(x, y)))
                .First(p => Mundo.ChaoDoBioma(bioma, mapa[p.X, p.Y]) && mapa.EhCaminhavel(p));
            var tesouroAntes = mundo.Tesouro;
            var noticiou = false;
            for (var k = 0; k < 12 && !noticiou; k++)
            {
                var bicho = Monstro.Criar(especie, onde, 1);
                mundo.Monstros[0].Add(bicho);
                gente.Andar = 0; gente.Posicao = onde; gente.Nivel = 30; gente.Vida = 100000;
                for (var i = 0; i < 20 && mundo.Monstros[0].Contains(bicho); i++) mundo.MatarParaTeste(gente, bicho);
                if (mundo.Monstros[0].Contains(bicho)) throw new Exception($"biomas: {especie} não morreu");
                noticiou = mundo.Cronica.Any(l => l.Contains(frase));
            }
            if (!noticiou) throw new Exception($"biomas: a crônica não contou o abate ({frase})");
            if (mundo.Tesouro <= tesouroAntes) throw new Exception($"biomas: {especie} não deixou saque");
        }
        (gente.Andar, gente.Posicao, gente.Nivel, gente.Vida, gente.Carga) = (andarAntes, posAntes, nivelAntes, Math.Min(vidaAntes, gente.VidaMaxima), cargaAntes);

        // excursão: quem sai rumo ao tesouro chega, saqueia (com crônica) e volta pra casa
        var chegou = false;
        mundo.EncherBausDeBiomaParaTeste();
        var baus = mundo.TesourosDeBioma.Where(p => mapa[p.X, p.Y] == TipoDeCelula.Bau && vila.Distancia(Alvo.Subir, p) != Andar.SemCaminho && vila.Distancia(Alvo.Tesouro, p) == 0).ToList();
        if (baus.Count < 6) throw new Exception($"biomas: só {baus.Count} baús de bioma de pé e alcançáveis");
        var alvo = baus[0];
        Posicao? ponto = null;
        for (var dx = -90; dx <= 90 && ponto is null; dx++)
            for (var dy = -60; dy <= 60 && ponto is null; dy++)
            {
                var q = new Posicao(alvo.X + dx, alvo.Y + dy);
                if (mapa.EhCaminhavel(q) && vila.Distancia(Alvo.Tesouro, q) is >= 30 and <= 60 && !mundo.Monstros[0].Any(m => Math.Abs(m.Posicao.X - q.X) + Math.Abs(m.Posicao.Y - q.Y) < 25)) ponto = q;
            }
        if (ponto is not { } partida) throw new Exception("biomas: sem ponto de partida pra excursão");
        var explorador = mundo.Habitantes.First(h => !h.Crianca && h.Id % 4 != 0 && h != gente);
        var antes = (explorador.Andar, explorador.Posicao, explorador.Oficio, explorador.Nivel);
        explorador.Oficio = Oficio.Explorador; explorador.Andar = 0; explorador.Posicao = partida; explorador.Nivel = 40; explorador.Vida = 100000;
        (explorador.Fome, explorador.Carga, explorador.Voltando, explorador.Treino, explorador.Folga, explorador.Expedicao, explorador.NaExcursao) = (0, 0, false, 0, 0, false, true);
        var cronicaAntes = mundo.Cronica.Count(l => l.Contains("saqueia"));
        for (var i = 0; i < 900 && !chegou; i++)
        {
            mundo.Avancar();
            chegou = mundo.Cronica.Count(l => l.Contains("saqueia")) > cronicaAntes || explorador.Voltando && explorador.Carga >= 4;
        }
        if (!chegou) throw new Exception($"biomas: a excursão não chegou ao tesouro (em {explorador.Posicao}, {explorador.Acao}, fome {explorador.Fome:0})");
        explorador.Vida = Math.Min(explorador.Vida, explorador.VidaMaxima);
        (explorador.Andar, explorador.Posicao, explorador.Oficio, explorador.Nivel) = antes;
        explorador.NaExcursao = false; explorador.Voltando = true;

        // save ida e volta, e save sem o campo dos baús de bioma
        var dados = mundo.Salvar();
        var de = Mundo.Carregar(dados, 9);
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("biomas: o save não volta igual");
        if (de.Monstros[0].Count(m => m.Especie == Especie.Escorpiao) != mundo.Monstros[0].Count(m => m.Especie == Especie.Escorpiao)) throw new Exception("biomas: os escorpiões não voltaram do save");
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        no.Remove("TesourosDeBioma");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 10);
        for (var i = 0; i < 200; i++) velho.Avancar();
        Console.WriteLine($"biomas ok · duna {cont[TipoDeCelula.Duna]} cacto {cont[TipoDeCelula.Cacto]} oásis {cont[TipoDeCelula.Oasis]} · mata densa {cont[TipoDeCelula.MataDensa]} cipó {cont[TipoDeCelula.Cipo]} lama {cont[TipoDeCelula.Lama]} · micélio {cont[TipoDeCelula.Micelio]} cogumelo {cont[TipoDeCelula.CogumeloGigante]} · tundra {cont[TipoDeCelula.Tundra]} pinheiro {cont[TipoDeCelula.Pinheiro]} · escorpiões {escorpioes.Count} aranhas {aranhas.Count} esporos {esporos.Count} ursos {ursos.Count} dentro do bioma · {baus.Count} baús · excursão chegou e saqueou · save ida e volta e sem o campo novo");
    }
}
