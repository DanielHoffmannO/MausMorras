using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Diplomacia com as vizinhas e ações nos lugares da vila (templo, torres).</summary>
public sealed partial class Mundo
{
    private const int PrecoDaAlianca = 150;
    internal const int PrecoDaBencao = 120, PrecoDoReforco = 60; // o terminal mostra os mesmos preços

    private long _bencaoAte;

    public HashSet<Posicao> Reforcadas { get; } = new();

    public bool BencaoPronta => Ciclo >= _bencaoAte;

    private void Aliar(Cidade c)
    {
        c.Aliada = true;
        Anotar($"** {c.Nome} sela uma aliança com a vila: as caravanas dela vêm mais cheias. **", Em(0, Centro(c)));
    }

    /// <summary>Alianças e tributos, no máximo uma tentativa por dia com cada cidade.</summary>
    public void Diplomatizar(string nome, string acao)
    {
        if (Cidades.FirstOrDefault(c => c.Nome == nome) is not { } c) return;
        if (Ciclo < c.ProximaDiplomacia) { Anotar($"(você) {c.Nome} só recebe outro enviado amanhã."); return; }
        if (c.RancorAte > Ciclo) { Anotar($"(você) {c.Nome} ainda guarda rancor e não quer conversa."); return; }

        switch (acao)
        {
            case "alianca":
                if (c.Aliada) { Anotar($"(você) {c.Nome} já é aliada."); return; }
                if (Tesouro < PrecoDaAlianca) { Anotar($"(você) Falta tesouro pra proposta: são {PrecoDaAlianca}."); return; }
                c.ProximaDiplomacia = Ciclo + CiclosPorDia;
                if (_random.Next(100) < 40 + c.Estagio * 15) { Tesouro -= PrecoDaAlianca; Aliar(c); return; }
                Tesouro -= PrecoDaAlianca / 2;
                c.RancorAte = Ciclo + CiclosPorDia * 2;
                Anotar($"!! {c.Nome} recusa a aliança, fica com os presentes e vira a cara por dois dias.", Em(0, Centro(c)));
                break;
            case "tributo":
                if (c.Aliada) { Anotar($"(você) Uma aliada não paga tributo: {c.Nome} é amiga."); return; }
                if (c.Gente < 25) { Anotar($"(você) {c.Nome} é pequena demais pra pagar tributo."); return; }
                c.ProximaDiplomacia = Ciclo + CiclosPorDia;
                if (_random.Next(2) == 0)
                {
                    var valor = c.Gente * 4;
                    Tesouro += valor;
                    c.Gente -= 3;
                    Anotar($"** {c.Nome} cede e paga {valor} de tributo, a contragosto. **", Em(0, Centro(c)));
                    return;
                }
                c.RancorAte = Ciclo + CiclosPorDia * 5;
                Anotar($"!! {c.Nome} nega o tributo e corta as caravanas por cinco dias.", Em(0, Centro(c)));
                break;
        }
    }

    private void PropoemAlianca()
    {
        var c = Cidades.Where(x => !x.Aliada && x.Estagio >= 1 && x.RancorAte <= Ciclo).OrderBy(_ => _random.Next()).First();
        Propor($"{c.Nome} quer aliança", $"A cidade oferece paz e comércio, se a vila pagar {PrecoDaAlianca} de tesouro pelo tratado.",
            "Assinar", "Recusar",
            new PesoDaDecisao(Custa(PrecoDaAlianca, 0, "paz e comércio com a cidade", 0), OpcaoPeso.Nada("a cidade guarda o tratado")), aceitar =>
            {
                if (!aceitar) { Anotar($"{c.Nome} guarda o tratado, por ora."); return; }
                if (Tesouro < PrecoDaAlianca) { Anotar("O tesouro não deu pro tratado."); return; }
                Tesouro -= PrecoDaAlianca;
                Aliar(c);
            });
    }

    private void ChegamPeregrinos()
    {
        var n = _random.Next(6, 13);
        Propor("Peregrinos na estrada", $"{n} peregrinos pedem pouso e pão (80 de comida). Dizem deixar oferendas, mas há quem ande de olho nas suas coisas.",
            "Hospedar", "Seguir viagem",
            new PesoDaDecisao(Custa(0, 80, $"{n * 20} de tesouro em oferendas", 1, nota: "1 chance em 5 de furto de 100 de tesouro"), OpcaoPeso.Nada("os peregrinos seguem viagem")), aceitar =>
            {
                if (!aceitar) { Anotar("Os peregrinos seguem viagem."); return; }
                Comida = Math.Max(0, Comida - 80);
                if (_random.Next(5) == 0)
                {
                    Tesouro = Math.Max(0, Tesouro - 100);
                    Anotar("!! Os peregrinos partem de madrugada, levando 100 de tesouro.");
                    return;
                }
                Tesouro += n * 20;
                foreach (var h in Habitantes.Where(h => h.Andar == 0 && !h.Crianca && _random.Next(3) == 0)) GanharExperiencia(h, h.Nivel);
                Anotar($"** Os peregrinos deixam {n * 20} de oferendas e abençoam a vila. **", Praca);
            });
    }

    /// <summary>"bencao" no templo cura quem está na vila; "reforcar" numa torre dobra o tiro dela.</summary>
    public void UsarLugar(string acao, Posicao p)
    {
        var mapa = Andares[0].Mapa;
        if (!mapa.DentroDosLimites(p.X, p.Y)) return;
        switch (acao)
        {
            case "bencao" when mapa[p.X, p.Y] == TipoDeCelula.Templo && TemTemplo:
                if (!BencaoPronta) { Anotar("(você) O templo já abençoou hoje."); return; }
                if (Tesouro < PrecoDaBencao) { Anotar($"(você) Falta tesouro pra oferenda: são {PrecoDaBencao}."); return; }
                Tesouro -= PrecoDaBencao;
                _bencaoAte = Ciclo + CiclosPorDia;
                var curados = 0;
                foreach (var h in Habitantes.Where(h => h.Andar == 0))
                {
                    if (h.Vida < h.VidaMaxima) curados++;
                    h.Vida = h.VidaMaxima;
                    h.Fome = Math.Min(h.Fome, 30);
                }
                Anotar($"** O templo abençoa a vila: {curados} feridos se levantam curados. **", Em(0, p));
                break;
            case "reforcar" when mapa[p.X, p.Y] == TipoDeCelula.Torre && PosicoesDasTorres.Contains(p):
                if (Reforcadas.Contains(p)) { Anotar("(você) Essa torre já está reforçada."); return; }
                if (Madeira < PrecoDoReforco) { Anotar($"(você) Falta madeira pro reforço: são {PrecoDoReforco}."); return; }
                Madeira -= PrecoDoReforco;
                Reforcadas.Add(p);
                Anotar("(você) A torre ganha reforço: atira com o dobro da força.", Em(0, p));
                break;
        }
    }
}
