using System.Text.Json.Nodes;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>
    /// Pesquisas novas (arcos, aço, muralhas reforçadas, mineração profunda): cada uma tem pré-requisito, custa, completa no prazo,
    /// dá um efeito medido (modesto, só a favor da vila), anota na crônica e persiste no save; save antigo chega sem nenhuma pronta.
    /// </summary>
    [Prova(430, "pesquisas2")]
    private static void ProvarPesquisas2()
    {
        var m = new Mundo(31);
        m.ConstruirParaTeste(ferraria: false, muralha: false);

        void Dinheiro(int tesouro, int madeira)
        {
            while (m.Tesouro < tesouro) m.InvocarPoder("tesouro");
            while (m.Madeira < madeira) m.InvocarPoder("madeira");
        }
        void Fazer(int n)
        {
            Dinheiro(3000, 1500);
            var (t, md) = (m.Tesouro, m.Madeira);
            m.Pesquisar(n);
            var p = Mundo.Pesquisas[n];
            if (m.PesquisaAtual != n || m.Tesouro != t - p.Tesouro || m.Madeira != md - p.Madeira) throw new Exception($"pesquisas2: {p.Nome} não começou ou não cobrou o custo");
            m.Pesquisar(n == 3 ? 4 : 3); // só uma por vez
            if (m.PesquisaAtual != n) throw new Exception("pesquisas2: duas pesquisas ao mesmo tempo");
            for (var i = 0; i < (p.Dias + 1) * Mundo.CiclosPorDia && m.PesquisaAtual >= 0; i++) m.Avancar();
            if (!m.Pesquisado(n) || m.PesquisaAtual != -1) throw new Exception($"pesquisas2: {p.Nome} não terminou no prazo");
            if (!m.Cronica.Any(c => c.Contains("Pesquisa pronta: " + p.Nome))) throw new Exception($"pesquisas2: sem crônica de {p.Nome}");
        }
        void NaoComeca(int n, string motivo)
        {
            Dinheiro(3000, 1500);
            var t = m.Tesouro;
            m.Pesquisar(n);
            if (m.PesquisaAtual >= 0 || m.Tesouro != t || m.Pesquisado(n)) throw new Exception($"pesquisas2: {Mundo.Pesquisas[n].Nome} começou sem {motivo}");
            if (m.FaltaParaPesquisar(n) is null) throw new Exception($"pesquisas2: sem aviso do que falta ({motivo})");
        }

        // a lista tem as 3 antigas e as 4 novas, com nome, efeito e custo
        if (Mundo.Pesquisas.Length != 7 || Mundo.Pesquisas.Skip(3).Any(p => p.Efeito.Length < 10 || p.Dias < 1 || p.Tesouro + p.Madeira <= 0)) throw new Exception("pesquisas2: lista de pesquisas errada");

        // pré-requisitos
        NaoComeca(Mundo.PesquisaArcos, "ferraria");
        NaoComeca(Mundo.PesquisaMuralhas, "muralha");
        m.ConstruirParaTeste(ferraria: true, muralha: false);
        NaoComeca(Mundo.PesquisaAco, "arados de ferro");
        NaoComeca(Mundo.PesquisaMineracao, "aço");

        // medidas feitas antes das pesquisas
        var guerreira = m.Habitantes.First(h => !h.Crianca);
        guerreira.Oficio = Oficio.Guerreira; guerreira.Andar = 0; guerreira.Expedicao = false; guerreira.Treino = 0; guerreira.Nivel = 5;
        double MediaDoGolpe(int arma)
        {
            var (velha, nivel) = (guerreira.Arma, guerreira.Nivel);
            guerreira.Arma = arma;
            var soma = 0; for (var i = 0; i < 600; i++) soma += m.CalcularGolpe(guerreira);
            guerreira.Arma = velha;
            return soma / 600.0;
        }
        var fraco = m.Habitantes.First(h => !h.Crianca && h.Id != guerreira.Id);
        fraco.Oficio = Oficio.Coletor; fraco.Andar = 0; fraco.Armadura = 0;
        double DanoMedio(int armadura, bool invasor)
        {
            var troll = Monstro.Criar(Especie.Gigante, new Posicao(5, 5), 1.0, invasor: invasor);
            var (velha, andar) = (fraco.Armadura, fraco.Andar);
            fraco.Armadura = armadura; fraco.Andar = 0;
            var soma = 0; for (var i = 0; i < 600; i++) soma += m.DanoNoHabitanteParaTeste(troll, fraco);
            fraco.Armadura = velha;
            return soma / 600.0;
        }
        var golpeAntes = MediaDoGolpe(16);
        var danoAntesNaArmadura = DanoMedio(12, true);
        var torreAntes = m.AlcanceDeTiroDasTorres;

        // --- arcos ---
        const int OX = 60, OY = 60;
        var mapa = m.Andares[0].Mapa;
        for (var x = OX; x < OX + 12; x++) for (var y = OY; y < OY + 6; y++) mapa[x, y] = TipoDeCelula.Grama;
        foreach (var antigo in m.Monstros[0].Where(k => k.Posicao.X >= OX - 8 && k.Posicao.X < OX + 20 && k.Posicao.Y >= OY - 8 && k.Posicao.Y < OY + 14).ToList()) m.Monstros[0].Remove(antigo);
        Monstro Cena(int distancia)
        {
            foreach (var antigo in m.Monstros[0].Where(k => k.Posicao.X >= OX - 8 && k.Posicao.X < OX + 20 && k.Posicao.Y >= OY - 8 && k.Posicao.Y < OY + 14).ToList()) m.Monstros[0].Remove(antigo);
            guerreira.Posicao = new Posicao(OX + 1, OY + 2); guerreira.Vida = guerreira.VidaMaxima; guerreira.Andar = 0;
            m.ZerarPausaDoArcoParaTeste();
            var alvo = Monstro.Criar(Especie.Orc, new Posicao(OX + 1 + distancia, OY + 2), 1.0, invasor: true);
            alvo.Vida = 100000;
            m.Monstros[0].Add(alvo);
            return alvo;
        }
        if (m.AtirarComArco(guerreira)) throw new Exception("pesquisas2: atirou sem ter pesquisado arcos");
        Fazer(Mundo.PesquisaArcos);
        var inimigo = Cena(3);
        var vida = inimigo.Vida;
        m.ZerarPausaDoArcoParaTeste();
        var flechas = m.FlechasDisparadas;
        var atirou = m.AtirarComArco(guerreira);
        if (!atirou || inimigo.Vida >= vida || m.FlechasDisparadas != flechas + 1) throw new Exception($"pesquisas2: a flecha a 3 casas não acertou (atirou {atirou}, vida {vida}->{inimigo.Vida}, flechas {flechas}->{m.FlechasDisparadas}, guerreira {guerreira.Oficio} vida {guerreira.Vida}/{guerreira.VidaMaxima} criança {guerreira.Crianca} exp {guerreira.Expedicao} andar {guerreira.Andar}, pesquisado {m.Pesquisado(Mundo.PesquisaArcos)})");
        if (vida - inimigo.Vida > 90) throw new Exception("pesquisas2: flecha forte demais");
        if (m.AtirarComArco(guerreira)) throw new Exception("pesquisas2: atirou sem pausa entre as flechas");
        var perto = Cena(1);
        if (m.AtirarComArco(guerreira) || perto.Vida != 100000) throw new Exception("pesquisas2: atirou em quem já estava colado");
        var longe = Cena(5);
        if (m.AtirarComArco(guerreira) || longe.Vida != 100000) throw new Exception("pesquisas2: atirou além do alcance");
        guerreira.Vida = 1;
        Cena(2); guerreira.Vida = 1;
        if (m.AtirarComArco(guerreira)) throw new Exception("pesquisas2: atirou ferida demais");
        if (m.AlcanceDeTiroDasTorres <= torreAntes) throw new Exception("pesquisas2: as torres não alcançam mais longe");

        // --- aço ---
        Fazer(0); // arados de ferro (pré-requisito)
        Fazer(Mundo.PesquisaAco);
        var guerreira14 = m.Habitantes.First(h => !h.Crianca && h.Id != guerreira.Id && h.Id != fraco.Id);
        guerreira14.Oficio = Oficio.Guerreira; guerreira14.Arma = 14; guerreira14.Armadura = 12;
        while (m.Tesouro < 20000) m.InvocarPoder("tesouro");
        var tesouroForja = m.Tesouro;
        m.ForjarParaTeste(guerreira14);
        if (guerreira14.Arma != 15 || tesouroForja - m.Tesouro != m.PrecoDaArmaParaTeste(14, true)) throw new Exception($"pesquisas2: a forja não passou do nível 14 ou cobrou errado (arma {guerreira14.Arma})");
        if (m.PrecoDaArmaParaTeste(14, true) <= 60 + 14 * 40) throw new Exception("pesquisas2: o nível novo da forja não custa mais");
        if (m.PrecoDaArmaParaTeste(5, true) != 60 + 5 * 40) throw new Exception("pesquisas2: o preço dos níveis baixos mudou");
        guerreira14.Arma = 18; guerreira14.Armadura = 15;
        m.ForjarParaTeste(guerreira14);
        if (guerreira14.Arma != 18 || guerreira14.Armadura != 15) throw new Exception("pesquisas2: a forja passou do limite do aço");
        var golpeDepois = MediaDoGolpe(16);
        if (golpeDepois < golpeAntes + 1.5) throw new Exception($"pesquisas2: o aço não melhorou o golpe ({golpeAntes:0.0} -> {golpeDepois:0.0})");
        var danoDepoisNaArmadura = DanoMedio(12, true);
        if (danoDepoisNaArmadura >= danoAntesNaArmadura) throw new Exception($"pesquisas2: o aço não melhorou a defesa ({danoAntesNaArmadura:0.0} -> {danoDepoisNaArmadura:0.0})");

        // --- mineração profunda ---
        (int Carga, int Desgaste) Seis() { var c = 0; var d = 0; for (var i = 0; i < 6; i++) { var (a, b) = m.ColheitaDeMinerio(); c += a; d += b; } return (c, d); }
        if (Seis() != (12, 12)) throw new Exception("pesquisas2: a mina mudou antes da pesquisa");
        Fazer(Mundo.PesquisaMineracao);
        var (carga, desgaste) = Seis();
        if (carga <= 12 || desgaste >= 12 || carga > 18 || desgaste < 6) throw new Exception($"pesquisas2: mineração sem efeito medido ou exagerada (carga {carga}, desgaste {desgaste} em 6 idas)");

        // --- muralhas reforçadas ---
        var danoSemMuralha = DanoMedio(0, true);
        var danoDeSelvagem = DanoMedio(0, false);
        if (m.FatorDeCasaNoFogoParaTeste() != 1) throw new Exception("pesquisas2: casa já mais firme sem a pesquisa");
        Fazer(Mundo.PesquisaMuralhas);
        var danoComMuralha = DanoMedio(0, true);
        if (danoComMuralha >= danoSemMuralha || danoComMuralha < danoSemMuralha * 0.8) throw new Exception($"pesquisas2: muralhas sem efeito modesto no dano ({danoSemMuralha:0.0} -> {danoComMuralha:0.0})");
        if (Math.Abs(DanoMedio(0, false) - danoDeSelvagem) > 0.6) throw new Exception("pesquisas2: muralhas mudaram o dano de quem não é invasor");
        if (m.FatorDeCasaNoFogoParaTeste() >= 1) throw new Exception("pesquisas2: muralhas não deixaram as casas mais firmes no fogo");

        // --- save: tudo pronto volta pronto; save antigo (sem o módulo) chega sem nenhuma pronta ---
        var bytes = m.Salvar();
        var salvo = Mundo.Carregar(bytes, 5);
        for (var n = 3; n < 7; n++) if (!salvo.Pesquisado(n)) throw new Exception($"pesquisas2: o save não guardou {Mundo.Pesquisas[n].Nome}");
        if (!salvo.Pesquisado(0)) throw new Exception("pesquisas2: o save perdeu os arados");
        if (salvo.AlcanceDeTiroDasTorres <= torreAntes) throw new Exception("pesquisas2: o efeito dos arcos não voltou com o save");
        var json = JsonNode.Parse(bytes)!.AsObject();
        if (json["Extras"]?["pesquisas2"] is null) throw new Exception("pesquisas2: o save não tem o módulo");
        SemModulo(json, "pesquisas2");
        var semModulo = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()), 6);
        for (var n = 3; n < 7; n++) if (semModulo.Pesquisado(n)) throw new Exception("pesquisas2: save antigo veio com pesquisa nova pronta");
        if (!semModulo.Pesquisado(0) || semModulo.AlcanceDeTiroDasTorres != torreAntes) throw new Exception("pesquisas2: save antigo veio sujo");
        for (var i = 0; i < 200; i++) semModulo.Avancar();
        if (!salvo.Salvar().AsSpan().SequenceEqual(Mundo.Carregar(salvo.Salvar(), 7).Salvar())) throw new Exception("pesquisas2: o save com pesquisas não volta igual");

        // --- a vila não fica mais fraca e a invasão continua do mesmo tamanho ---
        var a = new Mundo(40);
        var b = new Mundo(40);
        b.PesquisarTudoParaTeste();
        a.InvocarPoder("invasao"); b.InvocarPoder("invasao");
        var invasoresA = a.Monstros[0].Count(k => k.Invasor);
        var invasoresB = b.Monstros[0].Count(k => k.Invasor);
        if (invasoresA == 0 || invasoresA != invasoresB) throw new Exception($"pesquisas2: a invasão mudou de tamanho ({invasoresA} contra {invasoresB})");
        for (var i = 0; i < 2 * Mundo.CiclosPorDia; i++) { a.Avancar(); b.Avancar(); }
        if (b.Habitantes.Count == 0 || b.Habitantes.Count < a.Habitantes.Count / 2) throw new Exception($"pesquisas2: a vila ficou mais fraca com as pesquisas ({a.Habitantes.Count} contra {b.Habitantes.Count})");
        Console.WriteLine($"pesquisas2 ok · golpe {golpeAntes:0.0}->{golpeDepois:0.0} · dano na armadura {danoAntesNaArmadura:0.0}->{danoDepoisNaArmadura:0.0} · mina {carga}/6 cargas e desgaste {desgaste}/12 · muralhas {danoSemMuralha:0.0}->{danoComMuralha:0.0} · vila {a.Habitantes.Count} contra {b.Habitantes.Count}");
    }
}
