using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>
    /// Eventos do mundo: o portão (dia ímpar, intervalo, sem invasão nem festa, um por vez), a frequência baixa, e para cada evento:
    /// liga com aviso na crônica, as ondas chegam, o efeito se mede, termina com recompensa, a vila não fica mais fraca que sem ele
    /// e o save no meio do evento volta igual (e o save antigo, sem os campos, carrega).
    /// </summary>
    [Prova(170, "eventos")]
    private static void ProvarEventos()
    {
        const long Manha = 12L * Mundo.CiclosPorDia; // dia 13, de manhã: ímpar e longe do dia da festa
        var m = new Mundo(31);
        m.ForcarCiclo(Manha);
        if (!m.PodeIniciarEvento()) throw new Exception("eventos: numa manhã livre o evento devia poder ligar");
        m.ForcarCiclo(13L * Mundo.CiclosPorDia);
        if (m.PodeIniciarEvento()) throw new Exception("eventos: ligou em dia par (noite de invasão)");
        m.ForcarCiclo(10L * Mundo.CiclosPorDia);
        if (m.PodeIniciarEvento()) throw new Exception("eventos: ligou na véspera do dia da festa");
        m.ForcarCiclo(Manha);
        var intruso = Monstro.Criar(Especie.Goblin, m.Andares[0].Chegada + new Posicao(5, 5), 1.0, invasor: true);
        m.Monstros[0].Add(intruso);
        if (m.PodeIniciarEvento()) throw new Exception("eventos: ligou com uma invasão em andamento");
        m.Monstros[0].Remove(intruso);
        var noFesta = System.Text.Json.Nodes.JsonNode.Parse(m.Salvar())!.AsObject();
        noFesta["FestaTipo"] = 0; noFesta["FestaAte"] = Manha + 2000;
        var emFesta = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(noFesta.ToJsonString()), 6);
        if (!emFesta.EmFesta || emFesta.PodeIniciarEvento()) throw new Exception("eventos: ligou durante a festa");
        m.IniciarEvento(Mundo.DiaDeVento);
        if (m.PodeIniciarEvento()) throw new Exception("eventos: dois eventos ao mesmo tempo");
        m.ForcarCiclo(m.EventoAte);
        m.EncerrarEvento();
        var fim = m.Ciclo;
        for (var d = fim / Mundo.CiclosPorDia + 1; d < fim / Mundo.CiclosPorDia + 10; d++)
        {
            m.ForcarCiclo(d * Mundo.CiclosPorDia);
            if (m.PodeIniciarEvento()) throw new Exception("eventos: o intervalo mínimo de dias não foi respeitado");
        }
        var voltou = false;
        for (var d = fim / Mundo.CiclosPorDia + 10; d < fim / Mundo.CiclosPorDia + 16 && !voltou; d++)
        {
            m.ForcarCiclo(d * Mundo.CiclosPorDia);
            voltou = m.PodeIniciarEvento();
        }
        if (!voltou) throw new Exception("eventos: depois do intervalo o evento nunca pôde ligar de novo");

        // frequência: em 800 dias de manhãs sorteadas, raros e nunca colados
        var f = new Mundo(32);
        int vezes = 0, menorIntervalo = int.MaxValue; long ultimoInicio = -1;
        var porTipo = new int[4];
        for (var d = 8L; d < 808; d++)
        {
            f.ForcarCiclo(d * Mundo.CiclosPorDia);
            f.SortearEvento();
            if (!f.EventoAtivo) continue;
            if (f.Dia % 2 == 0) throw new Exception("eventos: o sorteio ligou em dia par");
            vezes++; porTipo[f.EventoTipo]++;
            if (ultimoInicio >= 0) menorIntervalo = (int)Math.Min(menorIntervalo, (f.Ciclo - ultimoInicio) / Mundo.CiclosPorDia);
            ultimoInicio = f.Ciclo;
            f.ForcarCiclo(f.EventoAte);
            f.EncerrarEvento();
        }
        if (vezes < 15 || vezes > 66 || menorIntervalo < Mundo.DiasEntreEventos || porTipo.Any(x => x == 0))
            throw new Exception($"eventos: frequência fora do esperado ({vezes} em 800 dias, menor intervalo {menorIntervalo}, por tipo {string.Join("/", porTipo)})");

        // saque da lua de sangue e da gosma: o mesmo abate rende mais com o evento ligado
        (int Tesouro, int Carga) Matar(Mundo w, Especie e)
        {
            var g = w.Habitantes.First(h => h.Oficio == Oficio.Guerreira && !h.Crianca && h.Andar == 0);
            var k = Monstro.Criar(e, g.Posicao, 1.0, invasor: true);
            w.Monstros[0].Add(k);
            var (t0, c0) = (w.Tesouro, g.Carga);
            w.LutaDinamica = false;
            for (var i = 0; i < 300 && w.Monstros[0].Contains(k); i++) w.Lutar(g, k);
            w.LutaDinamica = true;
            if (w.Monstros[0].Contains(k)) throw new Exception("eventos: o monstro de teste não morreu");
            return (w.Tesouro - t0, g.Carga - c0);
        }
        var cedo = new Mundo(33); cedo.ForcarCiclo(Manha + 450);
        var semLua = Matar(cedo, Especie.Goblin);
        cedo.IniciarEvento(Mundo.LuaDeSangue);
        if (!cedo.LuaVermelha) throw new Exception("eventos: a lua não ficou vermelha à noite");
        var comLua = Matar(cedo, Especie.Goblin);
        if (comLua.Tesouro < semLua.Tesouro + 3 || comLua.Carga != semLua.Carga + 1) throw new Exception($"eventos: o saque da lua de sangue não é maior (sem {semLua}, com {comLua})");
        var lodo = new Mundo(34); lodo.ForcarCiclo(Manha);
        var semLodo = Matar(lodo, Especie.Gosma);
        lodo.IniciarEvento(Mundo.ChuvaDeLodo);
        var comLodo = Matar(lodo, Especie.Gosma);
        if (comLodo.Tesouro < semLodo.Tesouro + 5) throw new Exception("eventos: a gosma não rende saque na chuva de lodo");

        var resumo = new List<string>();
        for (var tipo = 0; tipo < 4; tipo++)
        {
            var nome = Mundo.NomesDosEventos[tipo];
            var basal = new Mundo(35); basal.ForcarCiclo(Manha);
            var w = new Mundo(35); w.ForcarCiclo(Manha);
            var gente0 = w.Habitantes.Count;
            w.IniciarEvento(tipo);
            var (inicio, ate) = (w.Ciclo, w.EventoAte);
            if (!w.EventoAtivo || w.NomeDoEvento != nome || ate <= inicio) throw new Exception($"eventos: {nome} não ligou");
            if (!w.Cronica.Any(c => c.Contains(nome.ToUpperInvariant()))) throw new Exception($"eventos: {nome} não avisou na crônica");
            if (w.PodeIniciarEvento()) throw new Exception("eventos: aceitou outro durante um evento");

            var ganhos = new List<int>();
            bool salvou = false, viuLuaVermelha = false, viuRei = false, matouRei = false;
            long passos = 0, passos0 = w.PassosDeFogoDados, ciclosMedidos = 0;
            (int Comida, int Madeira, int Tesouro) antesDoFim = default;
            var guardas = 0;
            while (w.EventoAtivo && guardas++ < 1000)
            {
                if (w.Ciclo == ate - 1) antesDoFim = (w.Comida, w.Madeira, w.Tesouro);
                var inv0 = w.Monstros[0].Count(k => k.Invasor);
                var onda0 = w.EventoOnda;
                w.Avancar();
                if (w.EventoOnda > onda0 && w.EventoAtivo) ganhos.Add(w.Monstros[0].Count(k => k.Invasor) - inv0);
                if (w.LuaVermelha) viuLuaVermelha = true;
                if (tipo == Mundo.ExercitoDeGoblins && w.EventoOnda == 4 && !matouRei && w.Monstros[0].FirstOrDefault(k => k.Especie == Especie.ReiGoblin) is { } rei)
                {
                    viuRei = rei.Lado == 2;
                    var g = w.Habitantes.First(h => h.Oficio == Oficio.Guerreira && !h.Crianca && h.Andar == 0);
                    rei.Vida = 1; w.LutaDinamica = false;
                    for (var i = 0; i < 50 && w.Monstros[0].Contains(rei); i++) w.Lutar(g, rei);
                    w.LutaDinamica = true;
                    matouRei = !w.Monstros[0].Contains(rei);
                }
                // save no meio do evento: volta igual e continua de onde parou
                if (!salvou && (w.EventoOnda >= 1 || tipo == Mundo.DiaDeVento && w.Ciclo - inicio >= 300) && w.EventoAtivo)
                {
                    salvou = true;
                    passos += w.PassosDeFogoDados - passos0; ciclosMedidos += w.Ciclo - inicio;
                    var dados = w.Salvar();
                    var de = Mundo.Carregar(dados, 9);
                    if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception($"eventos: o save no meio de {nome} não volta igual");
                    if (de.EventoTipo != tipo || de.EventoOnda != w.EventoOnda || de.EventoAte != ate || de.EventoAbates != w.EventoAbates) throw new Exception($"eventos: {nome} voltou do save diferente");
                    w = de; passos0 = w.PassosDeFogoDados; inicio = w.Ciclo;
                }
            }
            if (w.EventoAtivo) throw new Exception($"eventos: {nome} nunca terminou");
            passos += w.PassosDeFogoDados - passos0; ciclosMedidos += w.Ciclo - inicio;
            if (!salvou) throw new Exception($"eventos: {nome} acabou sem passar pelo ponto do save");
            if (w.EventosFeitos != 1) throw new Exception($"eventos: {nome} não foi contado");
            var (dComida, dTesouro) = (w.Comida - antesDoFim.Comida, w.Tesouro - antesDoFim.Tesouro);

            switch (tipo)
            {
                case Mundo.LuaDeSangue:
                    if (!viuLuaVermelha) throw new Exception("eventos: a noite nunca ficou vermelha");
                    if (ganhos.Count != 3 || ganhos.Any(x => x < 3)) throw new Exception($"eventos: ondas da lua de sangue erradas ({string.Join(",", ganhos)})");
                    if (dTesouro < 80 || !w.Cronica.Any(c => c.Contains("lua vermelha se vai"))) throw new Exception($"eventos: lua de sangue sem recompensa ({dTesouro})");
                    break;
                case Mundo.ExercitoDeGoblins:
                    if (ganhos.Count != 4 || ganhos.Any(x => x < 3)) throw new Exception($"eventos: ondas do exército erradas ({string.Join(",", ganhos)})");
                    if (!viuRei || !matouRei || !w.Cronica.Any(c => c.Contains("derruba o REI GOBLIN"))) throw new Exception("eventos: o rei goblin não veio, não tinha 2x2 ou a crônica não contou a queda");
                    if (dTesouro < 250 || !w.Cronica.Any(c => c.Contains("foi vencido"))) throw new Exception($"eventos: exército vencido sem prêmio ({dTesouro})");
                    break;
                case Mundo.ChuvaDeLodo:
                    if (ganhos.Count < 6 || ganhos.Sum() < 10) throw new Exception($"eventos: poucas gosmas caíram ({string.Join(",", ganhos)})");
                    if (w.Monstros[0].Any(k => k.Especie == Especie.Gosma)) throw new Exception("eventos: sobraram gosmas depois da chuva");
                    if (dComida < 80 || !w.Cronica.Any(c => c.Contains("chuva de lodo passa"))) throw new Exception($"eventos: chuva de lodo sem recompensa ({dComida})");
                    break;
                default:
                    // o fogo anda a cada 3 ciclos (e não 5) e os barcos pescam mais
                    if (passos * 5 < ciclosMedidos * 3 / 2) throw new Exception($"eventos: o fogo não correu mais depressa no vento ({passos} passos em {ciclosMedidos} ciclos)");
                    if (dComida < 100 || !w.Cronica.Any(c => c.Contains("O vento amansa"))) throw new Exception($"eventos: dia de vento sem recompensa ({dComida})");
                    break;
            }
            if (tipo == Mundo.DiaDeVento)
            {
                w.IniciarEvento(Mundo.DiaDeVento);
                var (sorteio, ganho, passo) = (w.SorteioDoBarco, w.GanhoDoBarco, w.CiclosEntrePassosDoFogo);
                w.EncerrarEvento();
                if (sorteio >= w.SorteioDoBarco || ganho <= w.GanhoDoBarco || passo >= w.CiclosEntrePassosDoFogo) throw new Exception("eventos: o vento não acelerou os barcos e o fogo");
            }

            // a vila não fica mais fraca: mesma duração sem evento, quase a mesma gente
            while (basal.Ciclo < w.Ciclo) basal.Avancar();
            if (w.Habitantes.Count < gente0 * 85 / 100 || w.Habitantes.Count < basal.Habitantes.Count * 88 / 100)
                throw new Exception($"eventos: {nome} enfraqueceu a vila (gente {gente0} → {w.Habitantes.Count}, sem evento {basal.Habitantes.Count})");
            resumo.Add($"{nome} (ondas {string.Join("+", ganhos)}, gente {w.Habitantes.Count}/{basal.Habitantes.Count})");
        }

        // o rei que escapa: sem ele derrubado não há prêmio, só o aviso
        var fuga = new Mundo(36); fuga.ForcarCiclo(Manha);
        fuga.IniciarEvento(Mundo.ExercitoDeGoblins);
        fuga.ForcarCiclo(fuga.Ciclo + 560); fuga.Avancar();
        if (!fuga.Monstros[0].Any(k => k.Especie == Especie.ReiGoblin)) throw new Exception("eventos: o rei não apareceu na última onda");
        fuga.ForcarCiclo(fuga.EventoAte - 1);
        var cofre = fuga.Tesouro;
        fuga.Avancar();
        if (fuga.EventoAtivo || fuga.Tesouro > cofre + 100 || !fuga.Cronica.Any(c => c.Contains("o rei escapou"))) throw new Exception("eventos: rei vivo não devia dar o prêmio");

        // save antigo, sem os campos do evento, carrega sem evento
        var velho = System.Text.Json.Nodes.JsonNode.Parse(fuga.Salvar())!.AsObject();
        foreach (var campo in new[] { "EventoTipo", "EventoInicio", "EventoAte", "EventoOnda", "EventoAbates", "EventoUltimoFim", "EventoUltimoTipo", "EventosFeitos" }) velho.Remove(campo);
        SemModulo(velho, "eventos");
        var antigo = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(velho.ToJsonString()), 7);
        if (antigo.EventoAtivo || antigo.EventosFeitos != 0) throw new Exception("eventos: save antigo veio com evento");
        for (var i = 0; i < 50; i++) antigo.Avancar();
        Console.WriteLine($"eventos ok · {vezes} em 800 dias (menor intervalo {menorIntervalo} dias, por tipo {string.Join("/", porTipo)}) · {string.Join(" · ", resumo)} · save no meio e save antigo carregam");
    }
}
