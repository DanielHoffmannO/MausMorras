using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

/// <summary>A rotina de cada habitante: trabalhar, comer, descansar, treinar, explorar.</summary>
public sealed partial class Mundo
{
    private const int EstoqueCheio = 1500;
    private const int RaioDaPraca = 9;

    private void Agir(Habitante h)
    {
        if (h.Vida <= 0) return;
        var andar = Andares[h.Andar];
        h.Fome = Math.Min(100, h.Fome + FomePorCiclo);
        if (h.Fome >= 100 && Ciclo % 10 == 0) h.Vida--;

        if (h.Crianca) { Brincar(h, andar); return; }

        if (Monstros[h.Andar].FirstOrDefault(m => Distancia(m.Posicao, h.Posicao) <= 1) is { } inimigo)
        {
            Lutar(h, inimigo);
            return;
        }

        if (h.Ordem.Count > 0 && h.Vida >= h.VidaMaxima * 0.3) { Obedecer(h, andar); return; }
        h.Ordem.Clear();

        var limiar = h.Oficio == Oficio.Guerreira ? 0.35 : 0.5;
        if (h.Vida < h.VidaMaxima * limiar || h.Fome > 65 || h.Carga >= 12) h.Voltando = true;
        if (h.Voltando) { Voltar(h, andar); return; }

        if (Noite && h.Andar == 0 && h.Oficio is Oficio.Lenhador or Oficio.Coletor or Oficio.Pescador) { Dormir(h, andar); return; }
        if (h.Treino > 0) { Treinar(h, andar); return; }
        if (h.Oficio == Oficio.Guerreira) { Guerrear(h, andar); return; }

        if (h.Folga > 0)
        {
            h.Folga--;
            Passear(h, andar);
            return;
        }

        switch (h.Oficio)
        {
            case Oficio.Explorador: Explorar(h, andar); break;
            case Oficio.Coletor: Colher(h, andar, Alvo.Comida); break;
            case Oficio.Lenhador: Colher(h, andar, Alvo.Madeira); break;
            case Oficio.Pescador: Colher(h, andar, Alvo.Peixe); break;
        }
    }

    private void Obedecer(Habitante h, Andar andar)
    {
        h.Acao = h.Ordem.Count > 1 ? "cumprindo uma ordem" : "chegando ao destino";
        IrPara(h, andar, h.Ordem.Dequeue());
    }

    // --- crianças -----------------------------------------------------------------------------

    private void Brincar(Habitante h, Andar andar)
    {
        if (Ciclo - h.NascidoEm >= CiclosAteCrescer) { Crescer(h); return; }

        h.Fome = Math.Min(h.Fome, 60); // quem cuida das crianças dá de comer
        h.Acao = Noite ? "dormindo" : "brincando";
        if (Distancia(h.Posicao, andar.Chegada) > RaioDaPraca) Caminhar(h, andar, Alvo.Subir);
        else if (!Noite) Passear(h, andar);
    }

    // --- dia e noite --------------------------------------------------------------------------

    private void Dormir(Habitante h, Andar andar)
    {
        if (Distancia(h.Posicao, andar.Chegada) > RaioDaPraca)
        {
            h.Acao = "voltando pra casa";
            Caminhar(h, andar, Alvo.Subir);
            return;
        }
        Descarregar(h);
        h.Acao = "dormindo";
        h.Vida = Math.Min(h.VidaMaxima, h.Vida + 1);
        if (h.Fome > 40) Comer(h);
        if (h.Fome > 40 && Comida == 0) Forragear(h, andar);
    }

    // --- comida e descanso --------------------------------------------------------------------

    private void Voltar(Habitante h, Andar andar)
    {
        h.Expedicao = false;

        if (h.Andar > 0)
        {
            if (UsarAcampamento(h, andar)) return;
            h.Acao = "voltando pra vila";
            Subir(h, andar);
            return;
        }

        if (Comida == 0 && h.Fome > 40) { Forragear(h, andar); return; }

        if (Distancia(h.Posicao, andar.Chegada) > RaioDaPraca)
        {
            h.Acao = "voltando pra praça";
            Caminhar(h, andar, Alvo.Subir);
            return;
        }

        h.Acao = "descansando";
        Descarregar(h);
        if (h.Fome > 20) Comer(h);
        h.Vida = Math.Min(h.VidaMaxima, h.Vida + (TemEnfermaria ? 6 : 3));
        Forjar(h);

        if (h.Vida >= h.VidaMaxima * 0.9 && (h.Fome <= 25 || Comida == 0))
        {
            h.Voltando = false;
            if (TemArena && _random.Next(10) < 7) h.Treino = 150;
        }
        else Passear(h, andar);
    }

    /// <summary>Ferido, mas sem fome nem mochila cheia: um acampamento perto evita a viagem até a vila.</summary>
    private bool UsarAcampamento(Habitante h, Andar andar)
    {
        if (!_temAcampamento[h.Andar] || h.Fome > 65 || h.Carga >= 12) return false;
        var distancia = andar.Distancia(Alvo.Acampamento, h.Posicao);
        if (distancia >= 60) return false;

        if (distancia > 3) { h.Acao = "indo pro acampamento"; Caminhar(h, andar, Alvo.Acampamento); return true; }
        h.Acao = "descansando no acampamento";
        h.Vida = Math.Min(h.VidaMaxima, h.Vida + 3);
        if (h.Vida >= h.VidaMaxima * 0.9) h.Voltando = false;
        return true;
    }

    private void Descarregar(Habitante h)
    {
        if (h.Carga == 0) return;
        switch (h.Oficio)
        {
            case Oficio.Coletor or Oficio.Pescador: Comida += h.Carga; break;
            case Oficio.Lenhador: Madeira += h.Carga * 3; break;
            default: Tesouro += h.Carga * 5; break;
        }
        h.Carga = 0;
    }

    private void Comer(Habitante h)
    {
        if (Comida <= 0) return;
        Comida--;
        h.Fome = Math.Max(0, h.Fome - 40);
    }

    /// <summary>Com o estoque vazio, quem tem fome vai comer fruta direto do pé, em vez de esperar na praça.</summary>
    private void Forragear(Habitante h, Andar andar)
    {
        if (andar.Distancia(Alvo.Comida, h.Posicao) == 0)
        {
            h.Acao = "comendo frutas do mato";
            h.Fome = Math.Max(0, h.Fome - 4);
            return;
        }
        h.Acao = "procurando o que comer";
        if (!Caminhar(h, andar, Alvo.Comida)) Passear(h, andar);
    }

    private static int PrecoDaForja(int nivelAtual) => 60 + nivelAtual * 40;

    private void Forjar(Habitante h)
    {
        // guarda uma reserva até a arena e o mercado existirem
        if (!TemFerraria || Tesouro < 60 + (TemArena && TemMercado ? 0 : 100)) return;
        var guerreira = h.Oficio == Oficio.Guerreira;
        // cada melhoria custa mais que a anterior
        if (h.Arma < (guerreira ? 14 : 6) && Tesouro >= PrecoDaForja(h.Arma)) { Tesouro -= PrecoDaForja(h.Arma); h.Arma++; }
        else if (h.Armadura < (guerreira ? 12 : 6) && Tesouro >= PrecoDaForja(h.Armadura)) { Tesouro -= PrecoDaForja(h.Armadura); h.Armadura++; }
    }

    // --- trabalho -----------------------------------------------------------------------------

    private void Colher(Habitante h, Andar andar, Alvo alvo)
    {
        // com o estoque cheio não há por que ficar colhendo: a pessoa passeia pela vila
        if ((alvo == Alvo.Madeira ? Madeira : Comida) > EstoqueCheio)
        {
            h.Acao = "passeando";
            if (Distancia(h.Posicao, andar.Chegada) > 45) Caminhar(h, andar, Alvo.Subir);
            else Passear(h, andar);
            return;
        }

        if (andar.Distancia(alvo, h.Posicao) > 0)
        {
            h.Acao = alvo switch { Alvo.Comida => "procurando frutas", Alvo.Peixe => "procurando um bom lago", _ => "procurando madeira" };
            if (!Caminhar(h, andar, alvo)) Passear(h, andar);
            return;
        }

        h.Acao = alvo switch { Alvo.Comida => "colhendo frutas", Alvo.Peixe => "pescando", _ => "cortando madeira" };
        // o peixe não tem estação; fruta e lavoura rendem conforme o clima
        var sorte = alvo == Alvo.Peixe ? 4 : alvo == Alvo.Madeira ? 3 : SorteioDaColheita;
        if (_random.Next(sorte) != 0) return;

        h.Carga += 2;
        h.Folga = _random.Next(8, 30); // e vai procurar outro ponto
        if (alvo == Alvo.Madeira && _random.Next(4) == 0) Derrubar(h.Posicao);
    }

    private void Derrubar(Posicao junto)
    {
        var mapa = Andares[0].Mapa;
        foreach (var d in new[] { new Posicao(1, 0), new Posicao(-1, 0), new Posicao(0, 1), new Posicao(0, -1) })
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

    // --- cavernas -----------------------------------------------------------------------------

    private void Explorar(Habitante h, Andar andar)
    {
        if (h.Andar == 0) { Descer(h, andar, "indo pra caverna"); return; }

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
        if (h.Andar > 0 && andar.Profundidade <= 2 && Monstros[0].Any(m => m.Invasor))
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
