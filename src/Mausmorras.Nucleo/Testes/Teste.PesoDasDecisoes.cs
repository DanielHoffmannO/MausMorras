using System.Text.Json;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Toda decisão do jogo tem dica e peso coerentes com o que ela realmente cobra; a crônica lembra a escolha e o prazo.</summary>
    [Prova(700, "peso das decisões")]
    private static void ProvarPesoDasDecisoes()
    {
        const int tipos = 11;
        var cobertos = new HashSet<int>();
        for (var semente = 31; semente < 45 && cobertos.Count < tipos; semente++)
        {
            var baseDoMundo = new Mundo(semente);
            for (var i = 0; i < 400; i++) baseDoMundo.Avancar();
            for (var tipo = 0; tipo < tipos; tipo++)
            {
                if (cobertos.Contains(tipo)) continue;
                var m = Mundo.Carregar(baseDoMundo.Salvar(), semente);
                for (var i = 0; i < 4; i++) { m.InvocarPoder("comida"); m.InvocarPoder("tesouro"); }
                var antes = m.Salvar(); // o clone nasce antes da proposta (a guerra, por exemplo, só abre uma vez)
                if (!m.ProporParaTeste(tipo)) continue;
                cobertos.Add(tipo);
                ConferirPeso(m, tipo, antes);
            }
        }
        if (cobertos.Count != tipos)
            throw new Exception($"peso: só consegui propor {cobertos.Count} de {tipos} decisões (faltam {string.Join(",", Enumerable.Range(0, tipos).Except(cobertos))})");

        // o quadro leva o peso da decisão pendente, com o mesmo id
        var q = new Mundo(46);
        for (var i = 0; i < 30; i++) q.Avancar();
        q.ProporParaTeste(2);
        using var json = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(Quadro.De(q, 0, null, 1, true), JsonSerializerOptions.Web));
        var peso = json.RootElement.GetProperty("extras").GetProperty("pesoDecisao");
        if (peso.GetProperty("id").GetInt32() != q.DecisaoPendente!.Id) throw new Exception("peso: o quadro trouxe o peso de outra decisão");
        foreach (var lado in new[] { "sim", "nao" })
            foreach (var campo in new[] { "custo", "ganho", "risco", "riscoNome", "padrao" })
                if (!peso.GetProperty(lado).TryGetProperty(campo, out _)) throw new Exception($"peso: o quadro não traz {lado}.{campo}");
        if (!peso.GetProperty("nao").GetProperty("prudente").GetBoolean()) throw new Exception("peso: a segunda opção deveria ser a prudente");
        q.Decidir(q.DecisaoPendente.Id, false);
        using var depois = JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(Quadro.De(q, 0, null, 1, true), JsonSerializerOptions.Web));
        if (depois.RootElement.GetProperty("extras").GetProperty("pesoDecisao").ValueKind != JsonValueKind.Null) throw new Exception("peso: sobrou peso sem decisão");

        // sem resposta no prazo: a crônica avisa que valeu a opção prudente
        var p = new Mundo(47);
        for (var i = 0; i < 30; i++) p.Avancar();
        p.ProporParaTeste(2);
        var id = p.DecisaoPendente!.Id;
        for (var i = 0; i < Mundo.PrazoDaDecisao + 5 && p.DecisaoPendente?.Id == id; i++) p.Avancar();
        if (p.DecisaoPendente?.Id == id) throw new Exception("peso: a decisão não venceu no prazo");
        if (!p.Cronica.Any(c => c.Contains("(prazo)"))) throw new Exception("peso: a crônica não lembrou o prazo vencido");
        Console.WriteLine($"peso das decisões ok · {cobertos.Count} decisões com dica coerente com o custo cobrado");
    }

    private static void ConferirPeso(Mundo m, int tipo, byte[] antes)
    {
        var d = m.DecisaoPendente!;
        var nome = $"peso: decisão {tipo} ({d.Titulo})";
        var (sim, nao) = (d.Peso.Sim, d.Peso.Nao);
        foreach (var o in new[] { sim, nao })
        {
            if (o.Risco is < 0 or > 2) throw new Exception(nome + ": risco fora de 0..2");
            if (string.IsNullOrWhiteSpace(o.Ganho)) throw new Exception(nome + ": opção sem texto do que rende");
            if (o.Tesouro < 0 || o.Comida < 0 || o.Madeira < 0) throw new Exception(nome + ": custo negativo");
        }
        if (string.IsNullOrWhiteSpace(d.Peso.Aviso)) throw new Exception(nome + ": sem aviso");
        // coerência: o aviso acompanha o que as opções dizem
        if ((sim.Vidas || nao.Vidas) && d.Peso.Gravidade != 2) throw new Exception(nome + ": pode custar vidas mas não é grave");
        if (Math.Max(sim.Tesouro + sim.Comida, nao.Tesouro + nao.Comida) >= 150 && d.Peso.Gravidade == 0) throw new Exception(nome + ": custa muito mas está como barata");
        // a opção prudente (a segunda) nunca cobra mais que a primeira
        if (nao.Tesouro + nao.Comida + nao.Madeira > sim.Tesouro + sim.Comida + sim.Madeira) throw new Exception(nome + ": a prudente custa mais");
        if (nao.Risco > Math.Max(sim.Risco, 1) && !nao.Vidas) throw new Exception(nome + ": a prudente é mais arriscada sem avisar vidas");

        // recusar não gasta tesouro nem comida (só pode ganhar)
        // a decisão é reproduzida num clone: o efeito do clone não toca neste mundo
        var clone = Mundo.Carregar(antes, 99);
        if (!clone.ProporParaTeste(tipo)) throw new Exception(nome + ": o clone não propôs a decisão");
        var cloneNao = clone.DecisaoPendente!;
        var (t0, c0) = (clone.Tesouro, clone.Comida);
        clone.Decidir(cloneNao.Id, false);
        if (clone.Tesouro < t0 || clone.Comida < c0) throw new Exception(nome + ": recusar gastou tesouro ou comida");

        // aceitar cobra o que a dica diz
        (t0, c0) = (m.Tesouro, m.Comida);
        var gente = m.Habitantes.Count;
        m.Decidir(d.Id, true);
        var (gastoT, gastoC) = (t0 - m.Tesouro, c0 - m.Comida);
        // as festas de verão e outono devolvem tesouro por morador: a dica fala do que sai do cofre antes disso
        var devolve = tipo == 8 ? gente * 5 : 0;
        if (sim.Comida > 0 && gastoC != sim.Comida) throw new Exception($"{nome}: dica diz {sim.Comida} de comida, cobrou {gastoC}");
        if (sim.Tesouro > 0 && gastoT < sim.Tesouro - devolve) throw new Exception($"{nome}: dica diz {sim.Tesouro} de tesouro, cobrou {gastoT}");
        if (sim.Tesouro == 0 && sim.Nota == "" && gastoT > 0) throw new Exception($"{nome}: cobrou {gastoT} de tesouro que a dica não avisou");
        if (sim.Comida == 0 && gastoC > 0) throw new Exception($"{nome}: cobrou {gastoC} de comida que a dica não avisou");
        // a crônica lembra a escolha e a consequência
        if (!m.Cronica.Any(c => c.Contains("(você) " + d.Titulo))) throw new Exception(nome + ": a crônica não lembrou a escolha");
        if (m.Cronica.Count(c => c.StartsWith("[dia")) < 2) throw new Exception(nome + ": a crônica não trouxe a consequência");
    }
}
