namespace Mausmorras.Nucleo.Simulacao;

/// <summary>O que o jogador pode fazer contra os chefes: escolher a quem enfrentar, dar fúria às guerreiras ou chamá-las de volta.</summary>
public sealed partial class Mundo
{
    internal const int PrecoDaFuria = 300; // o terminal mostra o mesmo preço
    private const int CiclosDeFuria = 400;

    public void MandarExpedicao(int andar)
    {
        if (andar < 0 || andar >= Andares.Count) return;
        if (Habitantes.Any(h => h.Expedicao)) { Anotar("(você) Já há uma expedição em marcha."); return; }
        if (!ConvocarExpedicao(andar)) Anotar("(você) Faltam guerreiras fortes e descansadas para essa expedição.");
        else if (andar == 0) Anotar("(você) Uma expedição sai atrás dos chefes da mata.");
    }

    public void ChamarDeVolta()
    {
        var gente = Habitantes.Where(h => h.Expedicao).ToList();
        if (gente.Count == 0) return;
        foreach (var h in gente) { h.Expedicao = false; h.Voltando = true; }
        Anotar($"(você) A expedição é chamada de volta: {gente.Count} guerreiras.");
    }

    /// <summary>Paga a fúria: a expedição cura tudo e luta com mais força por um tempo.</summary>
    public void InvocarFuria()
    {
        var gente = Habitantes.Where(h => h.Expedicao).ToList();
        if (gente.Count == 0) { Anotar("(você) Não há expedição pra abençoar."); return; }
        if (Tesouro < PrecoDaFuria) { Anotar($"(você) A fúria custa {PrecoDaFuria} de tesouro."); return; }

        Tesouro -= PrecoDaFuria;
        foreach (var h in gente) { h.Vida = h.VidaMaxima; h.FuriaAte = Ciclo + CiclosDeFuria; }
        Anotar($"(você) A fúria de batalha desce sobre {gente.Count} guerreiras!", Em(gente[0]));
    }

    /// <summary>Quando o dragão cai, o povo pergunta o que fazer com o tesouro dele.</summary>
    private void PartilharOTesouroDoDragao()
    {
        if (DecisaoPendente is not null) { Tesouro += 3000; return; }
        Propor("O tesouro do dragão", "O covil estava cheio. Guardar tudo no cofre ou dividir com quem lutou e com o povo?",
            "Dividir", "Guardar no cofre",
            new PesoDaDecisao(Custa(0, 0, "+1000 de tesouro e experiência para todos", 0, nota: "abre mão de 2000 de tesouro"), OpcaoPeso.Nada("+3000 de tesouro no cofre")), aceitar =>
            {
                if (!aceitar) { Tesouro += 3000; Anotar("O tesouro do dragão vai pro cofre da vila: +3000."); return; }
                Tesouro += 1000;
                foreach (var h in Habitantes.Where(h => !h.Crianca)) GanharExperiencia(h, h.Nivel * 3);
                Anotar("** O ouro do dragão é repartido: todos aprendem com a vitória. **", Praca);
            });
    }

    /// <summary>De tempos em tempos a crônica lembra que há um chefe por aí, pra quem joga saber onde agir.</summary>
    private void AvisarDosChefes()
    {
        if (Ciclo % (CiclosPorDia * 3) != 0) return;
        if (OndeEstaODragao() is { } onde) Anotar($"O dragão ainda ronda a caverna {Andares[onde.Andar].Nome}.", onde);
    }
}
