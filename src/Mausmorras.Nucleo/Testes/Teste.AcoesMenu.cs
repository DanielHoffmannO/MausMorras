using System.Text.Json.Nodes;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Ações do menu do botão direito: chamar à praça, descansar, guardar, posto de guarda e demolir. Cada uma faz o efeito, recusa alvo inválido e (as que têm estado) volta do save.</summary>
    [Prova(320, "acoesmenu")]
    private static void ProvarAcoesDoMenu()
    {
        var m = new Mundo(21);
        for (var i = 0; i < 30; i++) m.Avancar();
        var mapa = m.Andares[0].Mapa;
        int Dist(Posicao a, Posicao b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
        void Alimentar(Habitante h) { h.Fome = 0; h.Vida = h.VidaMaxima; }

        // --- chamar à praça: vai, espera e volta ao trabalho ---
        var pessoa = m.Habitantes.First(h => !h.Crianca && h.Andar == 0 && h.Oficio != Oficio.Guerreira && !h.Expedicao);
        var crianca = m.Habitantes.FirstOrDefault(h => h.Crianca);
        if (m.ChamarParaPraca(-5) || (crianca is not null && m.ChamarParaPraca(crianca.Id))) throw new Exception("acoesmenu: chamou alvo inválido para a praça");
        Alimentar(pessoa);
        if (!m.ChamarParaPraca(pessoa.Id) || !m.Chamados.Any(c => c.Id == pessoa.Id)) throw new Exception("acoesmenu: o chamado à praça não valeu");
        var esperou = false;
        for (var i = 0; i < 1500 && m.Chamados.Any(c => c.Id == pessoa.Id); i++)
        {
            Alimentar(pessoa);
            m.Avancar();
            if (pessoa.Acao == "esperando na praça") esperou = true;
        }
        if (!esperou || m.Chamados.Any(c => c.Id == pessoa.Id)) throw new Exception("acoesmenu: a pessoa não foi à praça ou não foi liberada");

        // --- mandar descansar ---
        var cansada = m.Habitantes.First(h => !h.Crianca && h.Id != pessoa.Id);
        cansada.Vida = 3;
        if (m.MandarDescansar(-5) || !m.MandarDescansar(cansada.Id) || !cansada.Voltando) throw new Exception("acoesmenu: descansar não valeu ou aceitou id inválido");

        // --- guardar aqui ---
        var guerreira = m.Habitantes.FirstOrDefault(h => !h.Crianca && h.Andar == 0 && h.Oficio == Oficio.Guerreira && !h.Expedicao) ?? throw new Exception("acoesmenu: sem guerreira no mundo de prova");
        Alimentar(guerreira);
        if (m.GuardarAqui(pessoa.Id, guerreira.Posicao)) throw new Exception("acoesmenu: quem não é guerreira virou guarda");
        if (m.GuardarAqui(guerreira.Id, new Posicao(-3, -3))) throw new Exception("acoesmenu: guardou fora do mapa");
        Posicao? ponto = null;
        for (var r = 5; r <= 9 && ponto is null; r++)
            foreach (var (dx, dy) in new[] { (r, 0), (-r, 0), (0, r), (0, -r), (r, r), (-r, -r) })
                if (mapa.EhCaminhavel(guerreira.Posicao.X + dx, guerreira.Posicao.Y + dy)) { ponto = new Posicao(guerreira.Posicao.X + dx, guerreira.Posicao.Y + dy); break; }
        if (ponto is not { } alvo) throw new Exception("acoesmenu: sem ponto livre perto da guerreira");
        if (!m.GuardarAqui(guerreira.Id, alvo)) throw new Exception("acoesmenu: a guerreira não aceitou guardar");
        var chegou = false;
        for (var i = 0; i < 600 && !chegou; i++)
        {
            Alimentar(guerreira);
            m.Avancar();
            chegou = Dist(guerreira.Posicao, alvo) <= 2 && guerreira.Acao.Contains("guarda");
        }
        if (!chegou) throw new Exception("acoesmenu: a guerreira não chegou ao posto");

        // --- posto de guarda (várias guerreiras, três dias) ---
        if (m.PostoDeGuarda(new Posicao(-9, -9)) != 0) throw new Exception("acoesmenu: posto fora do mapa");
        var posto = m.PostoDeGuarda(m.Andares[0].Chegada);
        if (posto < 1 || posto > Mundo.GuardasPorPosto) throw new Exception($"acoesmenu: o posto chamou {posto} guerreiras");
        if (m.Chamados.Count(c => c.Tipo == Mundo.Chamado.Guarda) > Mundo.MaximoDeGuardasDoMenu) throw new Exception("acoesmenu: guardas demais");

        // --- save ida e volta (e save antigo sem o módulo) ---
        var salvo = m.Salvar();
        var volta = Mundo.Carregar(salvo, 5);
        if (volta.Chamados.Count != m.Chamados.Count || !volta.Salvar().AsSpan().SequenceEqual(salvo)) throw new Exception("acoesmenu: os chamados não voltaram iguais do save");
        var antigo = JsonNode.Parse(salvo)!.AsObject();
        SemModulo(antigo, "acoesmenu");
        if (Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(antigo.ToJsonString()), 6).Chamados.Count != 0) throw new Exception("acoesmenu: save antigo carregou com chamados");
        for (var i = 0; i < 100; i++) volta.Avancar();

        // --- demolir ---
        m.DarMadeira(2000);
        var praca = m.Andares[0].Chegada;
        Posicao? casa = null;
        for (var dx = 12; dx <= 60 && casa is null; dx += 3)
            foreach (var dy in new[] { -20, -12, 12, 20, 28 })
            {
                var p = new Posicao(praca.X + dx, praca.Y + dy);
                var antes = m.Casas;
                m.ConstruirEm("casa", p);
                if (m.Casas > antes) { casa = p; break; }
            }
        if (casa is not { } c0) throw new Exception("acoesmenu: não achou lote para a casa de prova");
        var madeira = m.Madeira; var casas = m.Casas;
        if (!m.Demolir(c0) || m.Casas != casas - 1 || m.Madeira <= madeira || mapa[c0.X, c0.Y] != TipoDeCelula.Grama) throw new Exception("acoesmenu: demolir a casa não fez efeito");
        if (m.Demolir(c0)) throw new Exception("acoesmenu: demoliu chão vazio");
        if (m.Demolir(new Posicao(-1, -1)) || m.Demolir(new Posicao(0, 0))) throw new Exception("acoesmenu: demoliu fora do alcance");

        // prédio único (borda de casa, meio de templo), castelo e muralha nunca caem
        for (var i = 0; i < 5; i++) for (var j = 0; j < 3; j++) mapa[c0.X + i, c0.Y + j] = i is >= 1 and <= 3 && j == 1 ? TipoDeCelula.Templo : TipoDeCelula.Casa;
        mapa[c0.X + 8, c0.Y] = TipoDeCelula.Castelo; mapa[c0.X + 9, c0.Y] = TipoDeCelula.Muralha; mapa[c0.X + 10, c0.Y] = TipoDeCelula.Torre;
        foreach (var (x, y) in new[] { (0, 0), (0, 1), (2, 1), (4, 2), (8, 0), (9, 0), (10, 0) })
            if (m.Demolir(new Posicao(c0.X + x, c0.Y + y))) throw new Exception($"acoesmenu: demoliu um prédio único ({x},{y})");
        for (var i = 0; i < 12; i++) for (var j = 0; j < 4; j++) mapa[c0.X + i, c0.Y + j] = TipoDeCelula.Grama;

        // torre e lavoura construídas
        foreach (var tipo in new[] { "torre", "lavoura" })
        {
            Posicao? onde = null;
            for (var dx = 6; dx <= 30 && onde is null; dx += 4)
            {
                var p = new Posicao(c0.X + dx, c0.Y);
                var antes = tipo == "torre" ? m.Torres : m.Lavouras;
                m.ConstruirEm(tipo, p);
                if ((tipo == "torre" ? m.Torres : m.Lavouras) > antes) onde = p;
            }
            if (onde is not { } o) { Console.WriteLine($"acoesmenu: sem lote para {tipo} (prova parcial)"); continue; }
            var mad = m.Madeira;
            if (!m.Demolir(o) || m.Madeira <= mad) throw new Exception($"acoesmenu: demolir {tipo} não fez efeito");
            if (mapa[o.X, o.Y] != TipoDeCelula.Grama) throw new Exception($"acoesmenu: {tipo} não virou grama");
        }
        for (var i = 0; i < 200; i++) m.Avancar();
        Console.WriteLine($"acoesmenu ok · praça, descanso, guarda, posto de {posto}, demolir e save");
    }
}
