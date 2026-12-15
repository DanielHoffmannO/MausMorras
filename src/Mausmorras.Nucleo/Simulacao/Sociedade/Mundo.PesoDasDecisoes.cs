namespace Mausmorras.Nucleo.Simulacao;

/// <summary>O que uma opção do cartão custa e pode render. Só descreve: as regras continuam em cada decisão.</summary>
/// <param name="Risco">0 baixo, 1 médio, 2 alto.</param>
/// <param name="Vidas">Pode custar vidas (da vila ou de quem pediu ajuda).</param>
/// <param name="Nota">Custo ou risco que não é recurso (ex.: abrir mão de tesouro).</param>
public sealed record OpcaoPeso(int Tesouro, int Comida, int Madeira, string Ganho, int Risco, bool Vidas, string Nota = "")
{
    public static OpcaoPeso Nada(string ganho = "nada muda") => new(0, 0, 0, ganho, 0, false);
}

/// <summary>O peso da decisão inteira: gravidade 0 barata, 1 pesada, 2 grave. Calculado das opções, nunca escolhido à mão.</summary>
public sealed record PesoDaDecisao(OpcaoPeso Sim, OpcaoPeso Nao)
{
    public int Gravidade
    {
        get
        {
            if (Sim.Vidas || Nao.Vidas || Math.Max(Sim.Risco, Nao.Risco) == 2) return 2;
            var gasto = Math.Max(Sim.Tesouro + Sim.Comida + Sim.Madeira, Nao.Tesouro + Nao.Comida + Nao.Madeira);
            return gasto >= 150 || Math.Max(Sim.Risco, Nao.Risco) == 1 ? 1 : 0;
        }
    }

    public string Aviso => Gravidade switch
    {
        2 => "Decisão grave: pode custar vidas ou muito tesouro",
        1 => "Decisão pesada: gasta recursos ou tem risco",
        _ => "Decisão barata"
    };

    public static string NomeDoRisco(int risco) => risco switch { 2 => "alto", 1 => "médio", _ => "baixo" };

    /// <summary>"300 de comida, 150 de tesouro" ou "nada".</summary>
    public static string Custo(OpcaoPeso o)
    {
        var partes = new List<string>();
        if (o.Tesouro > 0) partes.Add($"{o.Tesouro} de tesouro");
        if (o.Comida > 0) partes.Add($"{o.Comida} de comida");
        if (o.Madeira > 0) partes.Add($"{o.Madeira} de madeira");
        if (o.Nota != "") partes.Add(o.Nota);
        return partes.Count == 0 ? "nada" : string.Join(", ", partes);
    }
}

public sealed partial class Mundo
{
    private static OpcaoPeso Custa(int tesouro, int comida, string ganho, int risco, bool vidas = false, string nota = "") =>
        new(tesouro, comida, 0, ganho, risco, vidas, nota);

    /// <summary>Faz aparecer cada decisão do jogo (para o teste e para a foto). Devolve false se não dá para propô-la agora.</summary>
    public bool ProporParaTeste(int tipo)
    {
        DecisaoPendente = null;
        switch (tipo)
        {
            case 0: ChegamRefugiados(); break;
            case 1: ApareceMercador(); break;
            case 2: PedemFesta(); break;
            case 3: if (Cidades.Count == 0) return false; VizinhaPedeAjuda(); break;
            case 4:
                if (!Habitantes.Any(h => h.Andar > 0) && Habitantes.FirstOrDefault(h => !h.Crianca) is { } descendo) Mudar(descendo, 1, Andares[1].Chegada);
                if (!Habitantes.Any(h => h.Andar > 0)) return false;
                PedemSocorro();
                break;
            case 5:
                if (Cidades.Count == 0) return false;
                if (!Cidades.Any(c => !c.Aliada && c.Estagio >= 1 && c.RancorAte <= Ciclo)) // prepara uma cidade que aceite o tratado
                    (Cidades[0].Aliada, Cidades[0].Estagio, Cidades[0].RancorAte) = (false, Math.Max(1, Cidades[0].Estagio), 0);
                PropoemAlianca();
                break;
            case 6: ChegamPeregrinos(); break;
            case 7: PartilharOTesouroDoDragao(); break;
            case 8: ProporFesta(); break;
            case 9: if (Cidades.Count(c => c.Gente >= 12) < 2 || GuerraAtual is not null) return false; DeclararGuerra(); break;
            case 10: ProporEnigma(new List<Habitante>(), null); break;
            default: return false;
        }
        return DecisaoPendente is not null;
    }
}
