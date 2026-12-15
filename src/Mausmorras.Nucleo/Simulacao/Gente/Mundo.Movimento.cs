using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Explorar as cavernas, patrulhar e andar pelo mapa.</summary>
public sealed partial class Mundo
{
    // --- cavernas -----------------------------------------------------------------------------

    private void Explorar(Habitante h, Andar andar)
    {
        if (h.Andar == 0)
        {
            if (IrAoTesouroDeBioma(h, andar)) return;
            // quem passa perto de uma ruína com tesouro faz um desvio
            if (andar.Distancia(Alvo.Ouro, h.Posicao) is > 0 and < 40)
            {
                h.Acao = "saqueando ruínas";
                Caminhar(h, andar, Alvo.Ouro);
            }
            else Descer(h, andar, "indo pra caverna");
            return;
        }

        if (andar.Distancia(Alvo.Ouro, h.Posicao) < 14)
        {
            h.Acao = "buscando tesouro";
            Caminhar(h, andar, Alvo.Ouro);
            return;
        }

        if (QuerDescer(h, andar)) { Descer(h, andar, "descendo"); return; }

        h.Acao = "explorando";
        if (Caminhar(h, andar, Alvo.Fronteira)) return;
        h.Acao = "rondando";
        Passear(h, andar);
        if (_random.Next(200) == 0) h.Voltando = true;
    }

    /// <summary>
    /// Dentro de uma masmorra, vai-se ao primeiro andar ainda por explorar; passado isso, quanto maior
    /// o nível, mais fundo a pessoa se arrisca.
    /// </summary>
    private bool QuerDescer(Habitante h, Andar andar)
    {
        if (andar.Descidas.Count == 0) return false;

        var daMasmorra = Andares.Where(a => a.Masmorra == andar.Masmorra).ToList();
        var inexplorado = daMasmorra.OrderBy(a => a.Profundidade).FirstOrDefault(a => !a.Explorado);
        var maisFundo = daMasmorra.Max(a => a.Profundidade);
        var desejado = Math.Max(inexplorado?.Profundidade ?? 0, Math.Min(maisFundo, 1 + (h.Nivel - 1) / 2));
        return andar.Profundidade < desejado;
    }

    private void Descer(Habitante h, Andar andar, string acao)
    {
        h.Acao = acao;
        if (andar.Descidas.TryGetValue(h.Posicao, out var filho)) DescerPelaCorda(h, filho);
        else Caminhar(h, andar, Alvo.Descer);
    }

    // Um andar todo mapeado ganha um elevador de corda: quem passa por ele não precisa atravessá-lo a pé.
    // Sem isso a fome obrigava todo mundo a voltar antes de chegar nos andares fundos.
    private void DescerPelaCorda(Habitante h, int destino)
    {
        while (Andares[destino] is { Explorado: true, Descidas.Count: > 0 } passagem)
            destino = passagem.Descidas.Values.First();
        Mudar(h, destino, Andares[destino].Chegada);
    }

    private void Subir(Habitante h, Andar andar)
    {
        if (h.Posicao != andar.Chegada || andar.Pai is not { } pai) { Caminhar(h, andar, Alvo.Subir); return; }

        var destino = andar.NoPai;
        while (Andares[pai] is { Explorado: true, Pai: { } acima } passagem)
        {
            destino = passagem.NoPai;
            pai = acima;
        }
        Mudar(h, pai, destino);
    }

    private void Guerrear(Habitante h, Andar andar)
    {
        if (h.Expedicao) { Expedicionar(h, andar); return; }

        // invasão chama de volta quem está nos andares rasos
        if (h.Andar > 0 && andar.Profundidade <= 2 && _haInvasores)
        {
            h.Acao = "correndo pra defender a vila";
            Subir(h, andar);
            return;
        }

        var faro = h.Andar == 0 ? 90 : 35;
        if (h.Vida > h.VidaMaxima * 0.6 && andar.Distancia(Alvo.Monstro, h.Posicao) is > 0 and var d && d <= faro)
        {
            h.Acao = h.Andar == 0 ? "caçando na mata" : "caçando monstros";
            if (Caminhar(h, andar, Alvo.Monstro)) return;
        }

        // uma em cada três fica de guarda, rondando a vila
        if (h.Andar == 0 && h.Id % 3 == 0)
        {
            h.Acao = "patrulhando a vila";
            if (Distancia(h.Posicao, andar.Chegada) > 40) Caminhar(h, andar, Alvo.Subir);
            else Passear(h, andar);
            return;
        }

        Explorar(h, andar);
    }

    // --- movimento ----------------------------------------------------------------------------

    private bool Caminhar(Habitante h, Andar andar, Alvo alvo)
    {
        // um desvio ocasional evita que a multidão ande em fila indiana
        if (_random.Next(8) == 0) { Passear(h, andar); return true; }
        if (andar.Passo(alvo, h.Posicao, _random) is not { } p) return false;
        IrPara(h, andar, p);
        return true;
    }

    private void Passear(Habitante h, Andar andar)
    {
        // mantém o rumo por um tempo; sortear a cada passo faz a pessoa só tremer no lugar
        if (h.Rumo == default || _random.Next(7) == 0 || !andar.Mapa.EhCaminhavel(h.Posicao + h.Rumo)) h.Rumo = Sortear();
        var p = h.Posicao + h.Rumo;
        if (andar.Mapa.EhCaminhavel(p)) IrPara(h, andar, p);
    }

    private void IrPara(Habitante h, Andar andar, Posicao p)
    {
        h.Posicao = p;
        if (h.Andar > 0) andar.Revelar(p, 4);
        Pisar(h);
    }

    private void Mudar(Habitante h, int andar, Posicao destino)
    {
        h.Andar = andar;
        h.Posicao = destino;
        if (andar > 0) Andares[andar].Revelar(destino, 4);
    }
}
