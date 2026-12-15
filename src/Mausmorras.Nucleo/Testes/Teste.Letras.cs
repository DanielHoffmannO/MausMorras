using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Bardos cantam, feitos viram balada, escritores fecham livros, prestígio sobe, save ida e volta e save antigo.</summary>
    [Prova(120, "letras")]
    private static void ProvarLetras(Mundo m)
    {
        var gente = m.Habitantes.Where(h => !h.Crianca && h.Andar == 0 && !h.Expedicao && h.Vida > 0).ToList();
        var bardos = gente.Skip(0).Take(3).Select(h => h.Id).ToList();
        var escritores = gente.Skip(3).Take(2).Select(h => h.Id).ToList();
        m.MudarOficioDoGrupo(bardos, Oficio.Bardo);
        m.MudarOficioDoGrupo(escritores, Oficio.Escritor);
        m.ErguerBibliotecaParaTeste();

        // 1. o bardo canta
        var cantou = false;
        for (var i = 0; i < 1500 && !cantou; i++)
        {
            m.Avancar();
            cantou = m.Cantigas > 0 && m.Habitantes.Any(h => bardos.Contains(h.Id) && h.Acao.StartsWith("cantando"));
        }
        if (!cantou) throw new Exception("letras: nenhum bardo cantou");

        // 2. um feito, achado pela vila (chefe a mais), vira balada; cada tentativa começa num dia novo (as baladas têm limite por dia)
        Habitante heroi = null!;
        var composta = false;
        for (var tentativa = 0; tentativa < 4 && !composta; tentativa++)
        {
            while (m.Ciclo % Mundo.CiclosPorDia != 1) m.Avancar();
            // as invasões podem ter levado os bardos: chama reforços (ao menos um bardo vivo precisa existir pra compor)
            var reforco = m.Habitantes.Where(h => !h.Crianca && h.Andar == 0 && h.Vida > 0 && h.Oficio != Oficio.Bardo && h.Oficio != Oficio.Escritor).Skip(5).Take(3).Select(h => h.Id).ToList();
            m.MudarOficioDoGrupo(reforco, Oficio.Bardo);
            heroi = m.Habitantes.Where(h => !h.Crianca && h.Andar == 0 && h.Vida > 0 && h.Oficio is not (Oficio.Bardo or Oficio.Escritor) && !m.FeitosDe(h.Id).Any(f => f.Contains("derrubou um chefe"))).Skip(5).First();
            heroi.Nivel = Math.Max(heroi.Nivel, 12);
            for (var i = 0; i < 31; i++) m.Avancar(); // deixa a vila registrar o nível do herói
            if (!m.Habitantes.Contains(heroi) || heroi.Vida <= 0) continue;
            var baladas = m.Baladas;
            heroi.Chefes++;
            for (var i = 0; i < 31; i++) m.Avancar();
            composta = m.Habitantes.Contains(heroi) && m.FeitosDe(heroi.Id).Any(f => f.Contains("derrubou um chefe")) && m.Baladas > baladas && m.Cronica.Any(c => c.Contains("compõe a balada"));
        }
        if (!composta) throw new Exception($"letras: o feito não gerou balada (bardos vivos {m.Habitantes.Count(h => h.Oficio == Oficio.Bardo)}, baladas {m.Baladas})");

        // criança e nível baixo não ganham feito; e o limite de oito por herói
        var baixo = m.Habitantes.First(h => !h.Crianca && h.Id != heroi.Id && !bardos.Contains(h.Id)); var nivelBaixo = baixo.Nivel; baixo.Nivel = 2;
        if (m.RegistrarFeitoParaTeste(baixo, "feito de teste")) throw new Exception("letras: nível baixo ganhou feito");
        baixo.Nivel = nivelBaixo;
        for (var k = 0; k < 12; k++) m.RegistrarFeitoParaTeste(heroi, "façanha " + k);
        if (m.FeitosDe(heroi.Id).Count != 8) throw new Exception("letras: o herói deveria guardar só 8 feitos, tem " + m.FeitosDe(heroi.Id).Count);

        // 3. o escritor escreve a página e termina o livro
        var livros = m.Livros;
        for (var i = 0; i < 6000 && m.Livros == livros; i++) m.Avancar();
        if (m.Livros == livros) throw new Exception("letras: nenhum livro foi terminado");
        if (!m.Cronica.Any(c => c.Contains("terminou o livro de"))) throw new Exception("letras: o livro não foi pra crônica");
        var comPagina = m.Habitantes.FirstOrDefault(h => m.PaginaDe(h) is not null) ?? throw new Exception("letras: ninguém ganhou página");
        var pagina = m.PaginaDe(comPagina)!;
        if (!pagina.Contains("Feitos:") || !pagina.Contains("Família:") || !pagina.Contains("Inimigos:")) throw new Exception("letras: página incompleta");

        // 4. com livros, o prestígio sobe e viajantes chegam
        var prestigio = m.Prestigio;
        m.AcrescentarLivrosParaTeste(6);
        if (m.Prestigio <= prestigio && prestigio < 5) throw new Exception("letras: o prestígio não subiu com os livros"); // 5 é o teto: um mundo que já escreveu 15 livros não sobe mais
        var chegaram = m.ChegarViajantesParaTeste();
        if (chegaram == 0 && m.Habitantes.Count < Math.Min(m.LimiteDePopulacao, 360)) throw new Exception("letras: o prestígio não atraiu ninguém");

        // 5. save ida e volta (só heróis vivos de nível >= 5, até 8 feitos) e save antigo sem os campos
        var dados = m.Salvar();
        var de = Mundo.Carregar(dados, 5);
        if (de.Livros != m.Livros || de.Prestigio != m.Prestigio) throw new Exception("letras: os livros não voltaram do save");
        if (!de.FeitosDe(heroi.Id).SequenceEqual(m.FeitosDe(heroi.Id))) throw new Exception("letras: os feitos não voltaram do save");
        if (de.PaginaDe(comPagina) != m.PaginaDe(comPagina)) throw new Exception("letras: a página não voltou do save");
        var no = System.Text.Json.Nodes.JsonNode.Parse(dados)!.AsObject();
        if (no["Feitos"]!.AsObject().Any(e => e.Value!.AsArray().Count > 8)) throw new Exception("letras: o save guardou mais de 8 feitos");
        foreach (var chave in new[] { "Feitos", "Livros", "LivrosDe" }) no.Remove(chave);
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(no.ToJsonString()), 6);
        if (velho.Livros != 0 || velho.Prestigio != 0 || velho.FeitosDe(heroi.Id).Count != 0) throw new Exception("letras: o save antigo trouxe livros");
        for (var i = 0; i < 700; i++) velho.Avancar();
        Console.WriteLine($"letras ok · {m.Cantigas} cantigas · {m.Baladas} baladas · {m.Livros} livros · prestígio {m.Prestigio} · +{chegaram} viajantes · save antigo carrega");
    }
}
