using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Fogo: acende, espalha, a água e a pedra seguram, gente se fere e foge, chuva apaga, casa vira escombro e é refeita, árvore rebrota, save ida e volta.</summary>
    [Prova(150, "fogo")]
    private static void ProvarFogo()
    {
        var m = new Mundo(11);
        var mapa = m.Andares[0].Mapa;
        int Contar(int ox, int oy, int lado, params TipoDeCelula[] tipos) =>
            Enumerable.Range(ox, lado).Sum(x => Enumerable.Range(oy, lado).Count(y => tipos.Contains(mapa[x, y])));
        void Pintar(int ox, int oy, int lado, TipoDeCelula t) { for (var x = ox; x < ox + lado; x++) for (var y = oy; y < oy + lado; y++) mapa[x, y] = t; }
        const int OX = 100, OY = 100, L = 40;
        m.ForcarClima(0);

        // mata densa com casas, uma poça e uma pedra: o fogo tem de pegar, avançar e deixar casas em escombros
        var ok = false;
        int queimadas = 0, escombros = 0;
        for (var tentativa = 0; tentativa < 400 && !ok; tentativa++)
        {
            Pintar(OX, OY, L, TipoDeCelula.Arvore);
            for (var x = OX + 2; x < OX + L - 3; x += 6) for (var y = OY + 2; y < OY + L - 3; y += 6) for (var i = 0; i < 2; i++) for (var j = 0; j < 2; j++) mapa[x + i, y + j] = TipoDeCelula.Casa;
            mapa[OX + 20, OY + 20] = TipoDeCelula.Agua; mapa[OX + 21, OY + 20] = TipoDeCelula.Pedra;
            mapa[OX + 19, OY + 20] = TipoDeCelula.Estrada; mapa[OX + 20, OY + 21] = TipoDeCelula.Terra;
            if (!m.AcenderFogo(new Posicao(OX + 19, OY + 19), "Um raio cai")) throw new Exception("fogo: não acendeu na árvore");
            for (var passo = 0; passo < 600 && m.CelulasEmChamas > 0; passo++) m.PassoDoFogo();
            if (m.CelulasEmChamas != 0 || Contar(OX, OY, L, TipoDeCelula.Fogo) != 0) throw new Exception("fogo: o incêndio não acabou sozinho");
            if (mapa[OX + 20, OY + 20] != TipoDeCelula.Agua || mapa[OX + 21, OY + 20] != TipoDeCelula.Pedra || mapa[OX + 19, OY + 20] != TipoDeCelula.Estrada || mapa[OX + 20, OY + 21] != TipoDeCelula.Terra)
                throw new Exception("fogo: água, pedra, estrada ou terra pegaram fogo");
            queimadas = Contar(OX, OY, L, TipoDeCelula.Queimado);
            escombros = Contar(OX, OY, L, TipoDeCelula.Entulho);
            ok = queimadas >= 25 && escombros >= 1;
        }
        if (!ok) throw new Exception($"fogo: o incêndio nunca se espalhou (queimadas {queimadas}, escombros {escombros})");
        if (!m.Cronica.Any(l => l.Contains("incêndio na mata")) || !m.Cronica.Any(l => l.Contains("O incêndio acabou e destruiu"))) throw new Exception("fogo: a crônica não contou o incêndio");

        // casas queimadas são refeitas pela vila, com madeira, e as árvores rebrotam com os dias
        var casasPerdidas = escombros;
        var casasAntes = Contar(OX, OY, L, TipoDeCelula.Casa);
        m.Habitantes.ForEach(h => h.Posicao = m.Andares[0].Chegada);
        m.DarMadeira(5000);
        for (var i = 0; i < 400 && Contar(OX, OY, L, TipoDeCelula.Entulho) > 0; i++) m.ReconstruirCasas();
        if (Contar(OX, OY, L, TipoDeCelula.Entulho) != 0 || Contar(OX, OY, L, TipoDeCelula.Casa) != casasAntes + casasPerdidas) throw new Exception("fogo: as casas queimadas não foram reconstruídas");
        if (!m.Cronica.Any(l => l.Contains("reconstrói as casas"))) throw new Exception("fogo: a crônica não contou a reconstrução");
        m.ForcarCiclo(m.Ciclo + 4 * Mundo.CiclosPorDia);
        m.RebrotarOQueQueimou();
        if (Contar(OX, OY, L, TipoDeCelula.Queimado, TipoDeCelula.Cinzas) != 0) throw new Exception("fogo: o que queimou não rebrotou");
        if (Contar(OX, OY, L, TipoDeCelula.Arvore) < queimadas) throw new Exception("fogo: faltam árvores depois do rebrote");

        // quem está no fogo se fere e sai de lá
        const int GX = 200, GY = 100;
        Pintar(GX, GY, 7, TipoDeCelula.Grama);
        var pessoa = m.Habitantes.First(x => !x.Crianca);
        var centro = new Posicao(GX + 3, GY + 3);
        pessoa.Andar = 0; pessoa.Posicao = centro; pessoa.Vida = pessoa.VidaMaxima;
        m.AcenderFogo(centro, "Uma tocha cai");
        m.PassoDoFogo();
        if (pessoa.Vida >= pessoa.VidaMaxima || pessoa.Ferimento != "no incêndio") throw new Exception("fogo: quem estava no fogo não se feriu");
        if (mapa[pessoa.Posicao.X, pessoa.Posicao.Y] == TipoDeCelula.Fogo) throw new Exception("fogo: quem estava no fogo ficou parado nele");
        for (var passo = 0; passo < 200 && m.CelulasEmChamas > 0; passo++) m.PassoDoFogo();
        pessoa.Posicao = m.Andares[0].Chegada; pessoa.Vida = pessoa.VidaMaxima;

        // chuva apaga o fogo e salva o que ainda não queimou
        const int RX = 300, RY = 100;
        Pintar(RX, RY, 12, TipoDeCelula.Grama);
        for (var x = RX; x < RX + 12; x += 3) m.AcenderFogo(new Posicao(x, RY + 5), "Um raio cai");
        if (m.CelulasEmChamas == 0) throw new Exception("fogo: nada acendeu na grama");
        m.ForcarClima(1);
        for (var passo = 0; passo < 40 && m.CelulasEmChamas > 0; passo++) m.PassoDoFogo();
        if (m.CelulasEmChamas != 0) throw new Exception("fogo: a chuva não apagou");
        m.ForcarClima(0);

        // um dragão cuspindo fogo acende a mata
        Pintar(GX, GY, 7, TipoDeCelula.Grama);
        var dragao = Monstro.Criar(Especie.Dragao, centro, 1);
        for (var i = 0; i < 80 && m.CelulasEmChamas == 0; i++) m.SoprarFogo(dragao, centro);
        if (m.CelulasEmChamas == 0) throw new Exception("fogo: o dragão não acendeu nada");
        for (var passo = 0; passo < 200 && m.CelulasEmChamas > 0; passo++) m.PassoDoFogo();

        // save e carga com fogo no meio: a lista ativa volta do mapa
        Pintar(RX, RY, 12, TipoDeCelula.Grama);
        Pintar(OX, OY, 6, TipoDeCelula.Arvore);
        for (var x = OX; x < OX + 6; x++) m.AcenderFogo(new Posicao(x, OY + 2), "Um raio cai");
        var emChamas = m.CelulasEmChamas;
        var dados = m.Salvar();
        var de = Mundo.Carregar(dados, 5);
        if (de.CelulasEmChamas != emChamas || emChamas == 0) throw new Exception($"fogo: o fogo não voltou do save ({de.CelulasEmChamas} de {emChamas})");
        if (!de.Salvar().AsSpan().SequenceEqual(dados)) throw new Exception("fogo: o save com fogo não volta igual");
        for (var passo = 0; passo < 300 && de.CelulasEmChamas > 0; passo++) de.PassoDoFogo();
        if (de.CelulasEmChamas != 0) throw new Exception("fogo: o fogo carregado não acabou");
        for (var i = 0; i < 300; i++) de.Avancar();
        Console.WriteLine($"fogo ok · {queimadas} árvores e {casasPerdidas} pedaços de casa queimados · reconstrução, rebrote, chuva, dragão e save ida e volta");
    }
}
