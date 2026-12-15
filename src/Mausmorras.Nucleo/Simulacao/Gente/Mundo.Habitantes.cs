namespace Mausmorras.Nucleo.Simulacao;

/// <summary>A rotina de cada habitante: decidir o que fazer, brincar, dormir, comer e descansar.</summary>
public sealed partial class Mundo
{
    private const int RaioDaPraca = 9;

    private void Agir(Habitante h)
    {
        if (h.Vida <= 0) return;
        var andar = Andares[h.Andar];
        h.Fome = Math.Min(100, h.Fome + FomePorCiclo + (h.Andar == 0 ? DesgasteDoTerreno(andar.Mapa[h.Posicao.X, h.Posicao.Y]) : 0));
        if (h.NaExcursao && h.Fome > 45) h.Fome = 45; // a ração da excursão
        if (h.Fome >= 100 && Ciclo % 10 == 0) h.Vida--;

        if (h.Crianca) { Brincar(h, andar); return; }

        if (MonstroAoLado(h) is { } inimigo)
        {
            Lutar(h, inimigo);
            return;
        }

        if (h.Ordem.Count > 0 && h.Vida >= h.VidaMaxima * 0.3) { Obedecer(h, andar); return; }
        h.Ordem.Clear();
        if (CumprirChamado(h, andar)) return;

        var limiar = h.Oficio == Oficio.Guerreira ? 0.35 : 0.5;
        if (h.Vida < h.VidaMaxima * limiar || h.Fome > 65 || h.Carga >= 12) h.Voltando = true;
        if (h.Voltando) { Voltar(h, andar); return; }

        if (Noite && h.Andar == 0 && h.Oficio is Oficio.Lenhador or Oficio.Coletor or Oficio.Pescador or Oficio.Minerador or Oficio.Bardo or Oficio.Escritor) { Dormir(h, andar); return; }
        if (LutaDinamica && h.Oficio == Oficio.Guerreira && h.Treino == 0 && (AtirarComArco(h) || AvancarNaLuta(h, andar))) return;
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
            case Oficio.Explorador: if (!Cacar(h, andar)) Explorar(h, andar); break;
            case Oficio.Coletor: Colher(h, andar, Alvo.Comida); break;
            case Oficio.Lenhador: Colher(h, andar, Alvo.Madeira); break;
            case Oficio.Pescador: Colher(h, andar, Alvo.Peixe); break;
            case Oficio.Minerador: Colher(h, andar, Alvo.Minerio); break;
            case Oficio.Bardo: Cantar(h, andar); break;
            case Oficio.Escritor: Escrever(h, andar); break;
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
        h.NaExcursao = false;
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
        if (h.Carne > 0) { Comida += h.Carne; h.Carne = 0; }
        if (h.Carga == 0) return;
        switch (h.Oficio)
        {
            case Oficio.Coletor or Oficio.Pescador: Comida += CargaRendida(h.Carga); break;
            case Oficio.Minerador: Ganhar(Fonte.Minerio, h.Carga * 6); break;
            case Oficio.Lenhador: Madeira += CargaRendida(h.Carga) * 3; break;
            default: Ganhar(Fonte.Saque, h.Carga * 5); break;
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
        // e, depois, a reserva da próxima obra grande
        if (!TemFerraria || Tesouro < 60 + (TemArena && TemMercado ? 0 : 100) + ReservaAutomatica) return;
        var guerreira = h.Oficio == Oficio.Guerreira;
        // cada melhoria custa mais que a anterior (e com aço há níveis além do limite de antes, mais caros)
        var precoArma = PrecoDoNivel(h.Arma, LimiteAntigoDaArma(guerreira));
        var precoArmadura = PrecoDoNivel(h.Armadura, LimiteAntigoDaArmadura(guerreira));
        if (h.Arma < LimiteDaArma(guerreira) && PodeGastarAuto(precoArma, Fonte.Forja)) { Gastar(Fonte.Forja, precoArma); h.Arma++; }
        else if (h.Armadura < LimiteDaArmadura(guerreira) && PodeGastarAuto(precoArmadura, Fonte.Forja)) { Gastar(Fonte.Forja, precoArmadura); h.Armadura++; }
    }
}
