using System.Text.Json;
using System.Text.Json.Nodes;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    private static IEnumerable<Habitante> Adultos(Mundo m) => m.Habitantes.Where(h => !h.Crianca);

    private static void PorHumor(Mundo m, int humor)
    {
        foreach (var h in m.Habitantes) h.Humor = humor;
        m.RecalcularHumor();
    }

    private static bool TemCausa(Mundo m, Habitante h, string texto, int sinal) =>
        m.CausasDe(h, m.ContextoDaFamilia()).Any(c => c.Texto == texto && Math.Sign(c.Pontos) == sinal);

    private static double TaxaDe(int vezes, Func<bool> sorteio)
    {
        var n = 0;
        for (var i = 0; i < vezes; i++) if (sorteio()) n++;
        return n / (double)vezes;
    }

    /// <summary>Um mundo novo com a vila de mau humor, pronto para a decisão de raiva aparecer.</summary>
    private static Mundo MundoComRaiva(int semente, int humor)
    {
        var m = new Mundo(semente);
        PorHumor(m, humor);
        m.AvancarMoralDoDia();
        if (m.DecisaoPendente is not { Titulo: "Raiva na praça" }) throw new Exception($"moral: a raiva (ânimo {m.HumorDaVila:0}) não virou decisão");
        return m;
    }

    /// <summary>Moral: sobe e desce pelas causas, efeitos medidos e modestos, decisão de raiva, vila que não quebra sozinha, save ida e volta e save antigo.</summary>
    [Prova(310, "moral")]
    private static void ProvarMoral()
    {
        // ---- 1. o que sobe e o que desce ----
        var m = new Mundo(31);
        var h = Adultos(m).First();
        if (h.Humor != Mundo.HumorNeutro) throw new Exception("moral: o humor não começa neutro");
        h.Fome = 85;
        if (!TemCausa(m, h, "fome", -1)) throw new Exception("moral: fome não pesa");
        h.Fome = 0;
        if (!TemCausa(m, h, "barriga cheia", +1)) throw new Exception("moral: barriga cheia não anima");
        if (!TemCausa(m, h, "cofre vazio", -1)) throw new Exception("moral: cofre vazio não pesa");
        m.InvocarPoder("tesouro");
        if (TemCausa(m, h, "cofre vazio", -1)) throw new Exception("moral: com tesouro o cofre ainda pesa");
        m.InvocarPoder("comida"); m.InvocarPoder("comida");
        if (!TemCausa(m, h, "comida farta", +1)) throw new Exception("moral: comida farta não anima");
        m.Decretar(1);
        if (!TemCausa(m, h, "racionamento", -1)) throw new Exception("moral: racionamento não pesa");
        m.Decretar(2);
        if (!TemCausa(m, h, "jornada dupla", -1)) throw new Exception("moral: jornada dupla não pesa");
        m.Decretar(0);
        m.CasasQueimadasParaTeste(5);
        if (!TemCausa(m, h, "casas queimadas", -1)) throw new Exception("moral: casa queimada não pesa");
        m.CasasQueimadasParaTeste(0);
        h.Trabalhou = 20; h.Amostras = 20; h.Descansou = 0;
        if (!TemCausa(m, h, "muito trabalho sem descanso", -1)) throw new Exception("moral: trabalho sem descanso não pesa");
        h.Trabalhou = 5; h.Descansou = 12;
        if (!TemCausa(m, h, "descanso", +1)) throw new Exception("moral: descanso não anima");
        h.Trabalhou = h.Descansou = h.Amostras = 0;

        // festa (de verdade, pela decisão): sobe na hora e vira causa
        var antes = m.HumorDaVila;
        m.ProporFesta();
        m.Decidir(m.DecisaoPendente!.Id, true);
        if (m.HumorDaVila < antes + 3 || !TemCausa(m, h, "festa na praça", +1)) throw new Exception($"moral: a festa não animou ({antes:0.0} -> {m.HumorDaVila:0.0})");
        // vitória sobre um chefe
        antes = m.HumorDaVila;
        m.AbaterChefe(h, Monstro.Criar(Especie.Gigante, h.Posicao, 1));
        if (m.HumorDaVila < antes + 4 || !TemCausa(m, h, "vitória sobre um chefe", +1)) throw new Exception("moral: a vitória sobre o chefe não animou");
        // invasão sofrida
        antes = m.HumorDaVila;
        m.InvocarPoder("invasao");
        if (m.HumorDaVila > antes - 3 || !TemCausa(m, h, "invasão sofrida", -1)) throw new Exception("moral: a invasão não abalou");
        // derrota (muitas baixas numa noite)
        antes = m.HumorDaVila;
        m.Animar("derrota na defesa", -8, 3);
        if (m.HumorDaVila > antes - 3) throw new Exception("moral: a derrota não abalou");

        // balada do bardo
        var b = new Mundo(32);
        var gente = Adultos(b).Where(x => x.Andar == 0).Take(6).ToList();
        b.MudarOficioDoGrupo(gente.Take(2).Select(x => x.Id), Oficio.Bardo);
        var heroi = gente[5]; heroi.Nivel = 12;
        b.LiberarBaladasParaTeste();
        antes = b.HumorDaVila;
        b.RegistrarFeitoParaTeste(heroi, "derrubou um chefe");
        if (!b.Cronica.Any(c => c.Contains("compõe a balada")) || b.HumorDaVila <= antes) throw new Exception("moral: a balada não animou a vila");

        // morte de um parente: luto e queda (no meio do dia, sem a conta diária)
        var f = new Mundo(33);
        var (mae, pai, _) = f.CasarEDarFilho();
        while (f.Ciclo % Mundo.CiclosPorDia != 100) f.Avancar();
        pai.Humor = 60;
        var humorDoPai = pai.Humor;
        mae.Vida = 0;
        f.Avancar();
        if (f.Habitantes.Contains(mae)) throw new Exception("moral: a mãe não morreu no teste");
        if (pai.Humor > humorDoPai - 10 || pai.LutoAteDia <= f.Dia || !TemCausa(f, pai, "luto", -1)) throw new Exception("moral: a morte da mulher não abalou o marido");

        // fome da vila toda derruba o humor dia a dia; com tudo bem ele sobe
        var triste = new Mundo(34);
        triste.Decretar(2); // fome e jornada dupla juntas
        for (var d = 0; d < 6; d++) { foreach (var x in triste.Habitantes) x.Fome = 95; triste.AvancarMoralDoDia(); }
        var feliz = new Mundo(34);
        feliz.InvocarPoder("tesouro"); feliz.InvocarPoder("comida"); feliz.InvocarPoder("comida");
        for (var d = 0; d < 6; d++) { foreach (var x in feliz.Habitantes) x.Fome = 0; feliz.AvancarMoralDoDia(); }
        if (triste.HumorDaVila > 45 || feliz.HumorDaVila < 51 || feliz.HumorDaVila - triste.HumorDaVila < 10)
            throw new Exception($"moral: fome x fartura não separou o humor ({triste.HumorDaVila:0} x {feliz.HumorDaVila:0})");

        // ---- 2. efeitos medidos: modestos (no máximo ~15%) ----
        var e = new Mundo(35);
        var guerreira = Adultos(e).First(x => x.Oficio == Oficio.Guerreira);
        guerreira.Nivel = 10; guerreira.Arma = 3; guerreira.Expedicao = false; guerreira.FuriaAte = 0;
        double Golpe(int humor) { PorHumor(e, humor); return Enumerable.Range(0, 6000).Average(_ => e.CalcularGolpe(guerreira)); }
        double neutro = Golpe(50), alto = Golpe(100), baixo = Golpe(0);
        if (alto / neutro < 1.02 || alto / neutro > 1.15 || baixo / neutro > 0.98 || baixo / neutro < 0.82)
            throw new Exception($"moral: golpe fora da faixa modesta (baixo {baixo / neutro:0.00}, alto {alto / neutro:0.00})");

        double Carga(int humor) { PorHumor(e, humor); return 2 + TaxaDe(8000, () => e.CargaExtraPorHumor(guerreira) > 0) * 1 - TaxaDe(8000, () => e.PerdeuOTrabalhoPorHumor(guerreira)) * 2; }
        double cNeutra = Carga(50), cAlta = Carga(100), cBaixa = Carga(0);
        if (cAlta / cNeutra < 1.05 || cAlta / cNeutra > 1.2 || cBaixa / cNeutra > 0.95 || cBaixa / cNeutra < 0.8)
            throw new Exception($"moral: carga fora da faixa (baixa {cBaixa / cNeutra:0.00}, alta {cAlta / cNeutra:0.00})");

        double Xp(int humor) { PorHumor(e, humor); return Enumerable.Range(0, 6000).Average(_ => (double)e.AjustarPorHumor(guerreira, 10)); }
        double xpN = Xp(50), xpA = Xp(100), xpB = Xp(0);
        if (xpN != 10 || xpA < 10.8 || xpA > 11.6 || xpB > 9.2 || xpB < 8.4) throw new Exception($"moral: aprendizado fora da faixa ({xpB:0.00} / {xpN:0.00} / {xpA:0.00})");

        PorHumor(e, 90);
        var casar = TaxaDe(8000, e.HumorTrazCasamento); var adia = TaxaDe(8000, e.HumorAdiaCasamento);
        PorHumor(e, 15);
        var casarTriste = TaxaDe(8000, e.HumorTrazCasamento); var adiaTriste = TaxaDe(8000, e.HumorAdiaCasamento);
        var rival = TaxaDe(8000, e.HumorTrazRivalidade); var semFilho = TaxaDe(8000, e.HumorAdiaFilho);
        if (casar < 0.08 || casar > 0.2 || adia != 0 || casarTriste != 0 || adiaTriste < 0.08 || adiaTriste > 0.2 || rival < 0.08 || rival > 0.2 || semFilho < 0.08 || semFilho > 0.2)
            throw new Exception($"moral: casamentos/rivalidades/filhos fora da faixa ({casar:0.00} {adia:0.00} {casarTriste:0.00} {adiaTriste:0.00} {rival:0.00} {semFilho:0.00})");
        guerreira.Humor = 5;
        var foge = TaxaDe(6000, () => e.FogeDaExpedicao(guerreira));
        guerreira.Humor = 50;
        if (foge < 0.3 || foge > 0.55 || TaxaDe(2000, () => e.FogeDaExpedicao(guerreira)) != 0) throw new Exception($"moral: fuga de expedição fora da faixa ({foge:0.00})");

        // ---- 3. a raiva vira decisão: ceder, negociar, reprimir ou ignorar ----
        var c1 = MundoComRaiva(41, 8);
        c1.InvocarPoder("tesouro");
        var (hAntes, tAntes, gente1) = (c1.HumorDaVila, c1.Tesouro, c1.Habitantes.Count);
        c1.Decidir(c1.DecisaoPendente!.Id, true);
        if (c1.Tesouro != tAntes - 200 || c1.HumorDaVila < hAntes + 6 || c1.Habitantes.Count != gente1 || !c1.Cronica.Any(c => c.Contains("cede às exigências")))
            throw new Exception("moral: ceder não custou o combinado ou não subiu o humor");

        var c2 = MundoComRaiva(42, 8);
        c2.InvocarPoder("tesouro");
        (hAntes, tAntes) = (c2.HumorDaVila, c2.Tesouro);
        c2.Decidir(c2.DecisaoPendente!.Id, false);
        if (c2.DecisaoPendente is not { Titulo: "Sem ceder" }) throw new Exception("moral: 'outra saída' não abriu negociar/reprimir");
        c2.Decidir(c2.DecisaoPendente.Id, true);
        if (c2.Tesouro > tAntes - 1 || c2.Tesouro < tAntes - 60 || c2.HumorDaVila < hAntes + 1) throw new Exception("moral: negociar não custou pouco e acalmou um pouco");

        var c3 = MundoComRaiva(43, 8);
        hAntes = c3.HumorDaVila;
        c3.Decidir(c3.DecisaoPendente!.Id, false);
        c3.Decidir(c3.DecisaoPendente!.Id, false);
        var rebelde = Adultos(c3).First();
        rebelde.Humor = 0;
        if (!c3.EmOrdem || c3.HumorDaVila > hAntes - 3) throw new Exception("moral: reprimir devia derrubar o humor e trazer a ordem");
        if (c3.FatorDeHumor(rebelde) < -0.35) throw new Exception("moral: com a ordem imposta o humor baixo ainda pesa por inteiro");

        // ignorada no extremo, a decisão faz gente largar a vila; as causas seguram a conta (sem o humor ser refeito no meio)
        var c4 = MundoComRaiva(44, 0);
        var gente4 = c4.Habitantes.Count;
        if (c4.HumorDaVila >= Mundo.LimiteDoExtremo) throw new Exception("moral: o teste do extremo precisa de humor muito baixo");
        for (var i = 0; i < Mundo.PrazoDaDecisao + 5 && c4.PartidasPorRaiva == 0; i++) c4.Avancar();
        if (c4.PartidasPorRaiva < 2 || c4.Habitantes.Count > gente4 - 2 || !c4.Cronica.Any(c => c.Contains("largam a vila"))) throw new Exception("moral: ignorar a raiva extrema não fez ninguém partir");

        // ---- 4. sem o jogador fazer nada ruim, a vila não fica mais fraca nem quebra ----
        Mundo Rodar(bool moral)
        {
            var w = new Mundo(7) { MoralLigada = moral };
            for (var i = 0; i < 4 * Mundo.CiclosPorDia; i++) w.Avancar();
            return w;
        }
        var sem = Rodar(false);
        var com = Rodar(true);
        if (com.Revoltas > 0 || com.PartidasPorRaiva > 0 || com.HumorDaVila < 40) throw new Exception($"moral: a vila sozinha entrou em revolta (ânimo {com.HumorDaVila:0}, revoltas {com.Revoltas})");
        if (com.Habitantes.Count < sem.Habitantes.Count * 0.85) throw new Exception($"moral: a vila com moral ficou menor ({com.Habitantes.Count} x {sem.Habitantes.Count})");
        double NivelMedio(Mundo w) => Adultos(w).Average(x => x.Nivel);
        if (NivelMedio(com) < NivelMedio(sem) * 0.85) throw new Exception("moral: a vila com moral aprende bem menos");
        if (com.Historia.Count < 3 || com.Historia.Any(r => r.Humor is < 1 or > 100)) throw new Exception("moral: o humor não entrou no gráfico da história");

        // ---- 5. quadro, save ida e volta e save antigo ----
        var json = JsonSerializer.SerializeToUtf8Bytes(Quadro.De(com, 0, null, 1, true), JsonSerializerOptions.Web);
        using (var doc = JsonDocument.Parse(json))
        {
            var moralJson = doc.RootElement.GetProperty("extras").GetProperty("moral");
            if (moralJson.GetProperty("vila").GetInt32() < 1 || !moralJson.GetProperty("gente").TryGetProperty(com.Habitantes[0].Id.ToString(), out var um) || um.GetArrayLength() != 2)
                throw new Exception("moral: o quadro não leva o humor da vila e de cada um");
        }
        Adultos(com).First().Humor = 77;
        com.Animar("teste", 6, 2);
        var salvo = com.Salvar();
        var volta = Mundo.Carregar(salvo, 3);
        if (!volta.Salvar().AsSpan().SequenceEqual(salvo)) throw new Exception("moral: o save não volta igual");
        if (Math.Abs(volta.HumorDaVila - com.HumorDaVila) > 0.001 || !volta.Habitantes.Select(x => x.Humor).SequenceEqual(com.Habitantes.Select(x => x.Humor))) throw new Exception("moral: os humores não voltaram do save");
        if (JsonNode.Parse(salvo)!["Extras"]?["moral"] is null) throw new Exception("moral: o save não levou o módulo");

        var velho = JsonNode.Parse(salvo)!.AsObject();
        SemModulo(velho, "moral");
        var antigo = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(velho.ToJsonString()), 4);
        if (antigo.Habitantes.Any(x => x.Humor != Mundo.HumorNeutro) || Math.Abs(antigo.HumorDaVila - Mundo.HumorNeutro) > 0.001 || antigo.Revoltas != 0)
            throw new Exception("moral: o save antigo (sem o módulo) não veio neutro");
        for (var i = 0; i < 700; i++) antigo.Avancar();
        for (var i = 0; i < 700; i++) volta.Avancar();
        Console.WriteLine($"moral ok · golpe {baixo / neutro:0.00}/{alto / neutro:0.00} · carga {cBaixa / cNeutra:0.00}/{cAlta / cNeutra:0.00} · vila em 4 dias: ânimo {com.HumorDaVila:0}, {com.Habitantes.Count} x {sem.Habitantes.Count} sem moral · raiva: ceder, negociar, reprimir e partidas ({c4.PartidasPorRaiva}) · save antigo carrega");
    }
}
