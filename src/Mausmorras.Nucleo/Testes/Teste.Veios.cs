using System.Text.Json.Nodes;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>
    /// A jazida visível encolhe: 100% / 50% / 10% / 0% do minério dão o número esperado de veios (de fora para dentro),
    /// nada que não seja pedra ou veio é tocado, ao zerar vira terreno comum e o save mantém o estado.
    /// </summary>
    [Prova(430, "veios")]
    private static void ProvarVeios()
    {
        var m = new Mundo(21, 400, 280);
        var mapa = m.Andares[0].Mapa;
        var d = m.Depositos.Where(x => x.Estado == EstadoDeDeposito.Aberto).OrderBy(x => x.Id).First();
        var outras = m.Depositos.Where(x => x.Estado == EstadoDeDeposito.Aberto && x.Id != d.Id).ToList();

        bool Perto(Deposito dep, int x, int y) => Math.Abs(x - dep.X) <= Mundo.RaioDoVeio && Math.Abs(y - dep.Y) <= Mundo.RaioDoVeio;
        List<Posicao> Veios(MapaDaMasmorra mp, Deposito dep)
        {
            var l = new List<Posicao>();
            for (var x = dep.X - Mundo.RaioDoVeio; x <= dep.X + Mundo.RaioDoVeio; x++)
                for (var y = dep.Y - Mundo.RaioDoVeio; y <= dep.Y + Mundo.RaioDoVeio; y++)
                    if (mp[x, y] == TipoDeCelula.Veio) l.Add(new Posicao(x, y));
            return l;
        }
        TipoDeCelula[,] Foto(MapaDaMasmorra mp)
        {
            var f = new TipoDeCelula[mp.Largura, mp.Altura];
            for (var x = 0; x < mp.Largura; x++) for (var y = 0; y < mp.Altura; y++) f[x, y] = mp[x, y];
            return f;
        }
        // só mudou célula da jazida, e só de pedra para veio (ou o contrário, ou entulho/terra ao zerar)
        void SoMudouAJazida(TipoDeCelula[,] antes, Deposito dep, bool zerou, string quando)
        {
            for (var x = 0; x < mapa.Largura; x++)
                for (var y = 0; y < mapa.Altura; y++)
                {
                    var a = antes[x, y]; var b = mapa[x, y];
                    if (a == b) continue;
                    if (!Perto(dep, x, y)) throw new Exception($"veios: {quando} mexeu fora da jazida em {x},{y} ({a} -> {b})");
                    var ok = (a is TipoDeCelula.Pedra or TipoDeCelula.Veio && b is TipoDeCelula.Pedra or TipoDeCelula.Veio)
                        || (zerou && a is TipoDeCelula.Pedra or TipoDeCelula.Veio && b is TipoDeCelula.Entulho)
                        || (zerou && x == dep.X && y == dep.Y && a == TipoDeCelula.Mina && b == TipoDeCelula.Terra);
                    if (!ok) throw new Exception($"veios: {quando} trocou {a} por {b} em {x},{y}");
                }
        }

        // 1. mina cheia: todos os veios (a regra de quantos vem da função, e dá a capacidade inteira a 100%)
        d.Restante = d.Inicial;
        m.AjustarVeios(d);
        var cheio = Veios(mapa, d);
        if (cheio.Count < 3) throw new Exception($"veios: mina cheia com poucos veios ({cheio.Count})");
        if (cheio.Count > Mundo.VeiosPorMina) throw new Exception("veios: veios demais na mina cheia");
        var capacidade = cheio.Count;
        if (Mundo.VeiosQueDevemSobrar(d.Inicial, d.Inicial, capacidade) != capacidade) throw new Exception("veios: 100% não dá a capacidade inteira");
        var outrasAntes = outras.ToDictionary(x => x.Id, x => Veios(mapa, x).Count);

        // 2. 50%, 10%, 0,5% e 0: o número esperado, sempre dentro do que já havia (some de fora para dentro) e sem mexer fora da jazida
        var anterior = cheio;
        foreach (var (fracao, esperado) in new[] { (0.5, (capacidade * 5 + 9) / 10), (0.1, (capacidade + 9) / 10), (0.005, (capacidade + 9) / 10) })
        {
            var antes = Foto(mapa);
            d.Restante = Math.Max(1, (int)(d.Inicial * fracao));
            m.AjustarVeios(d);
            var agora = Veios(mapa, d);
            if (agora.Count != esperado) throw new Exception($"veios: com {fracao:P1} deviam sobrar {esperado} veios, sobraram {agora.Count}");
            if (agora.Any(p => !anterior.Contains(p))) throw new Exception($"veios: com {fracao:P1} apareceu veio onde já tinha sumido");
            SoMudouAJazida(antes, d, false, $"{fracao:P1}");
            anterior = agora;
        }
        // o veio mais perto da mina é o último a sumir: quem sobra a 10% está tão perto quanto qualquer outro de antes
        d.Restante = d.Inicial / 10; m.AjustarVeios(d);
        var ultimo = Veios(mapa, d);
        int Cheb(Posicao p) => Math.Max(Math.Abs(p.X - d.X), Math.Abs(p.Y - d.Y));
        if (ultimo.Count == 0 || ultimo.Min(Cheb) > cheio.Min(Cheb)) throw new Exception("veios: o último veio não é o mais perto da mina");

        // 3. o save mantém o estado (veios e mapa) e a carga não reabre nada; save antigo (sem depósitos) recompõe veios cheios
        var salvo = m.Salvar();
        var volta = Mundo.Carregar(salvo, 5);
        if (!volta.Salvar().AsSpan().SequenceEqual(salvo)) throw new Exception("veios: o save com veios não volta igual");
        var dv = volta.Depositos.First(x => x.Id == d.Id);
        if (!Veios(volta.Andares[0].Mapa, dv).SequenceEqual(ultimo)) throw new Exception("veios: os veios mudaram ao carregar");
        var antigo = JsonNode.Parse(salvo)!.AsObject();
        SemModulo(antigo, "depositos");
        var migrado = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(antigo.ToJsonString()), 6);
        var dm = migrado.Depositos.First(x => x.Estado == EstadoDeDeposito.Aberto && x.X == d.X && x.Y == d.Y);
        if (Veios(migrado.Andares[0].Mapa, dm).Count != (capacidade * 10 + 9) / 10) throw new Exception("veios: save antigo não ganhou a jazida cheia");

        // 4. zerar: a mina e os veios somem de vez, vira terreno comum (com no máximo um resto de entulho), e nada fora da jazida muda
        d.Restante = d.Inicial / 10;
        var antesZero = Foto(mapa);
        m.ExtrairDoDeposito(new Posicao(d.X - 1, d.Y), d.Restante + 5);
        if (m.Depositos.Contains(d)) throw new Exception("veios: o depósito zerado continua registrado");
        if (mapa[d.X, d.Y] != TipoDeCelula.Terra) throw new Exception("veios: a mina zerada não virou terra");
        if (Veios(mapa, d).Count != 0) throw new Exception("veios: sobrou veio depois de zerar");
        SoMudouAJazida(antesZero, d, true, "zerar");
        var entulho = 0;
        for (var x = d.X - Mundo.RaioDoVeio; x <= d.X + Mundo.RaioDoVeio; x++)
            for (var y = d.Y - Mundo.RaioDoVeio; y <= d.Y + Mundo.RaioDoVeio; y++)
                if (antesZero[x, y] == TipoDeCelula.Veio && mapa[x, y] == TipoDeCelula.Entulho) entulho++;
        if (entulho > 4) throw new Exception("veios: entulho demais depois de zerar");
        foreach (var o in outras) if (Veios(mapa, o).Count != outrasAntes[o.Id]) throw new Exception("veios: esgotar uma mina mexeu nos veios de outra");

        // 5. depois de zerada, carregar não traz de volta nem mina nem veio
        var s2 = m.Salvar();
        var v2 = Mundo.Carregar(s2, 8);
        if (v2.Andares[0].Mapa[d.X, d.Y] == TipoDeCelula.Mina || Veios(v2.Andares[0].Mapa, d).Count != 0) throw new Exception("veios: a mina esgotada voltou ao carregar");
        if (!v2.Salvar().AsSpan().SequenceEqual(s2)) throw new Exception("veios: o save depois de esgotar não volta igual");
    }
}
