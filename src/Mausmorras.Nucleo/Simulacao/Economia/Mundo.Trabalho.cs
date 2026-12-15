using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Colher, pescar, cortar madeira e treinar.</summary>
public sealed partial class Mundo
{
    private const int EstoqueCheio = 1500;

    // --- trabalho -----------------------------------------------------------------------------

    private void Colher(Habitante h, Andar andar, Alvo alvo)
    {
        // com o estoque cheio não há por que ficar colhendo: a pessoa passeia pela vila
        if (alvo != Alvo.Minerio && (alvo == Alvo.Madeira ? Madeira : Comida) > EstoqueCheio)
        {
            h.Acao = "passeando";
            if (Distancia(h.Posicao, andar.Chegada) > 45) Caminhar(h, andar, Alvo.Subir);
            else Passear(h, andar);
            return;
        }

        // com píer na margem, parte dos pescadores pesca de barco (a menos que o píer esteja fora de alcance)
        if (alvo == Alvo.Peixe && PodeUsarBarco(h) && andar.Distancia(Alvo.Pier, h.Posicao) != Andar.SemCaminho) alvo = Alvo.Pier;

        if (andar.Distancia(alvo, h.Posicao) > 0)
        {
            h.Acao = alvo switch { Alvo.Pier => "indo pro barco", Alvo.Comida => "procurando frutas", Alvo.Peixe => "procurando um bom lago", Alvo.Minerio => "procurando uma mina", _ => "procurando madeira" };
            if (!Caminhar(h, andar, alvo)) Passear(h, andar);
            return;
        }

        h.Acao = alvo switch { Alvo.Pier => "pescando de barco", Alvo.Comida => "colhendo frutas", Alvo.Peixe => "pescando", Alvo.Minerio => "minerando", _ => "cortando madeira" };
        // o peixe não tem estação; fruta e lavoura rendem conforme o clima
        var sorte = alvo == Alvo.Pier ? SorteioDoBarco : alvo == Alvo.Peixe ? 4 : alvo == Alvo.Minerio ? 3 : alvo == Alvo.Madeira ? 3 : SorteioDaColheita;
        if (_random.Next(sorte) != 0 || PerdeuOTrabalhoPorHumor(h)) return;

        var (cargaDaMina, desgasteDaMina) = alvo == Alvo.Minerio ? ColheitaDeMinerio() : (2, 2);
        h.Carga += (alvo == Alvo.Pier ? GanhoDoBarco : cargaDaMina) + CargaExtraPorHumor(h); // o barco rende o dobro por pescaria, e com mais sorte
        h.Folga = alvo == Alvo.Pier ? _random.Next(1, DiaDeVentoAtivo ? 5 : 8) : _random.Next(8, 30); // e vai procurar outro ponto
        if (alvo == Alvo.Minerio && h.Andar == 0) ExtrairDoDeposito(h.Posicao, desgasteDaMina); // a mina é finita
        if (alvo == Alvo.Madeira && _random.Next(4) == 0) Derrubar(h.Posicao);
    }

    private void Derrubar(Posicao junto)
    {
        var mapa = Andares[0].Mapa;
        foreach (var d in Lados)
        {
            var p = junto + d;
            if (mapa[p.X, p.Y] != TipoDeCelula.Arvore) continue;
            mapa[p.X, p.Y] = TipoDeCelula.Grama;
            return;
        }
    }

    private void Treinar(Habitante h, Andar andar)
    {
        if (!TemArena) { h.Treino = 0; return; }
        if (andar.Distancia(Alvo.Arena, h.Posicao) > 0)
        {
            h.Acao = "indo treinar na arena";
            if (!Caminhar(h, andar, Alvo.Arena)) h.Treino = 0;
            return;
        }
        h.Acao = "treinando na arena";
        h.Treino--;
        if (Ciclo % 3 == 0) GanharExperiencia(h, 1);
    }
}
