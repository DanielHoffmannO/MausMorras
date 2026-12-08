using Mausmorras.Nucleo.Entidades;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>Traços e traumas: o quanto cada pessoa arrisca.</summary>
public sealed partial class EstadoDoJogo
{
    private TracoDePersonalidade TracoAleatorio() => (TracoDePersonalidade)_random.Next(3);

    private double LimiarFrioEfetivo(Personagem p)
    {
        var ajusteTraco = p.Traco switch
        {
            TracoDePersonalidade.Caseira => AjusteDeLimiarCaseira,
            TracoDePersonalidade.Aventureira => AjusteDeLimiarAventureira,
            _ => 0.0
        };
        return Math.Clamp(LimiarTemperaturaParaBuscarAbrigo + ajusteTraco - p.AversaoAoFrio * AjusteDeLimiarPorAversao, 0.1, 0.9);
    }

    private double LimiarFomeEfetivo(Personagem p) =>
        Math.Clamp(LimiarFomeParaBuscarComida - p.AversaoAFome * AjusteDeLimiarPorAversao, 0.1, 0.9);

    private double LimiarSonoEfetivo(Personagem p) =>
        Math.Clamp(LimiarSonoParaDormir - p.AversaoAoSono * AjusteDeLimiarPorAversao, 0.1, 0.9);

    private int DistanciaMaximaEfetiva(Personagem p)
    {
        var ajusteTraco = p.Traco switch
        {
            TracoDePersonalidade.Caseira => AjusteDeDistanciaCaseira,
            TracoDePersonalidade.Aventureira => AjusteDeDistanciaAventureira,
            _ => 0
        };
        var ajusteAversao = (int)(p.AversaoAoFrio * AjusteDeDistanciaPorAversaoAoFrio);
        return Math.Max(10, DistanciaMaximaDeCacaDaCasa + ajusteTraco - ajusteAversao);
    }

    // presenciar a morte de alguem da casa deixa quem sobrou mais precavido com a mesma causa
    private void RegistrarTraumaPorMorte(Personagem falecido, string causa)
    {
        var sobreviventes = _personagens.Where(o => !ReferenceEquals(o, falecido) && o.Vida > 0).ToList();
        if (sobreviventes.Count == 0)
            return;

        foreach (var sobrevivente in sobreviventes)
        {
            switch (causa)
            {
                case "frio": sobrevivente.AversaoAoFrio++; break;
                case "fome": sobrevivente.AversaoAFome++; break;
                case "sono": sobrevivente.AversaoAoSono++; break;
                case "expedicao": sobrevivente.AversaoAExpedicao++; break;
            }
        }

        var nomeDaCausa = causa switch { "frio" => "frio", "fome" => "fome", "expedicao" => "os perigos da masmorra", _ => "cansaço" };
        AdicionarMensagem(sobreviventes.Count > 1
            ? $"Depois disso, os sobreviventes ficam mais precavidos com {nomeDaCausa}."
            : $"Depois disso, quem sobrou fica mais precavido com {nomeDaCausa}.");
    }

    // experiencia propria: sobreviver a um perigo real tambem deixa marca, nao so testemunhar a
    // morte de outro -- mesmo ajuste que RegistrarTraumaPorMorte aplica aos sobreviventes, mas
    // disparado pela PROPRIA quase-morte da pessoa. atribuido com precisao a quem estava causando
    // dano de verdade no momento (Fome/Temperatura/Sono no ponto exato onde AtualizarNecessidade/
    // AtualizarTemperatura aplicam dano) -- nao a qualquer necessidade so um pouco elevada, que por
    // essa altura ja teria cruzado o limiar "efetivo" de qualquer jeito e diluiria a atribuicao
    private void RegistrarTraumaPorQuaseMorte(Personagem p)
    {
        if (p.Fome >= FomeMaxima) p.AversaoAFome++;
        if (p.Temperatura <= TemperaturaCritica) p.AversaoAoFrio++;
        if (p.Sono >= SonoMaximo) p.AversaoAoSono++;
    }

    // tempo seguro reduz gradualmente o trauma acumulado -- sem isso a aversao so cresce pra sempre
    // e uma vila que sobrevive muitos turnos vira permanentemente hiper-cautelosa, sem arco de
    // recuperacao (mesmo gate de EstaNaVila/EstaSeguro que AtualizarRegeneracao usa)
    private void AtualizarCuraDeAversao()
    {
        if (_turno % IntervaloDeCuraDeAversao != 0)
            return;

        double Diminuir(double v) => Math.Max(0, v - CuraDeAversaoPorIntervalo);

        foreach (var p in _personagens)
        {
            if (p.Vida <= 0 || !EstaNaVila(p) || !EstaSeguro(p))
                continue;

            p.AversaoAoFrio = Diminuir(p.AversaoAoFrio);
            p.AversaoAFome = Diminuir(p.AversaoAFome);
            p.AversaoAoSono = Diminuir(p.AversaoAoSono);
            p.AversaoAExpedicao = Diminuir(p.AversaoAExpedicao);
        }
    }
}
