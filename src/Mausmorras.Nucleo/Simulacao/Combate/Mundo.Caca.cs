using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

public enum Caca { Cervo, Javali }

/// <summary>Um bicho de caça da mata: pacífico, só reage quando ferido.</summary>
public sealed class Presa
{
    public Caca Tipo { get; set; }
    public Posicao Posicao { get; set; }
    public int Vida { get; set; }
    /// <summary>Ciclos que faltam de susto (cervo foge) ou de fúria (javali revida) depois de levar um golpe.</summary>
    public int Susto { get; set; }
}

/// <summary>Cervos e javalis vagam pela mata; exploradores caçadores abatem e trazem carne pra vila.</summary>
public sealed partial class Mundo
{
    private int CervosNaMata => PorBicho(36);
    private int JavalisNaMata => PorBicho(14);

    public List<Presa> Presas { get; } = new();
    /// <summary>Quantos bichos de caça foram abatidos desde que o servidor subiu (só estatística).</summary>
    public int Cacadas { get; private set; }
    private bool _presasPovoadas;

    private static int VidaDaPresa(Caca tipo) => tipo == Caca.Cervo ? 14 : 26;
    private static int CarneDaPresa(Caca tipo) => tipo == Caca.Cervo ? 8 : 14;

    private void AvancarCaca()
    {
        if (!_presasPovoadas) { _presasPovoadas = true; if (Presas.Count == 0) RepovoarCaca(tudoDeUmaVez: true); }
        if (Ciclo % 60 == 0) RepovoarCaca();
        MoverPresas();
    }

    private void RepovoarCaca(bool tudoDeUmaVez = false)
    {
        foreach (var (tipo, quantos) in new[] { (Caca.Cervo, CervosNaMata), (Caca.Javali, JavalisNaMata) })
        {
            var faltam = quantos - Presas.Count(p => p.Tipo == tipo);
            for (var i = 0; i < (tudoDeUmaVez ? faltam : Math.Min(1, faltam)); i++)
                for (var tentativa = 0; tentativa < 100; tentativa++)
                {
                    var vila = Andares[0];
                    var p = new Posicao(_random.Next(2, vila.Mapa.Largura - 2), _random.Next(2, vila.Mapa.Altura - 2));
                    if (!PodePastar(p)) continue;
                    Presas.Add(new Presa { Tipo = tipo, Posicao = p, Vida = VidaDaPresa(tipo) });
                    break;
                }
        }
    }

    /// <summary>Mato aberto, longe da praça e das cidades vizinhas.</summary>
    private bool PodePastar(Posicao p) =>
        Andares[0].Mapa[p.X, p.Y] is TipoDeCelula.Grama or TipoDeCelula.Flor or TipoDeCelula.Terra
        && Distancia(p, Andares[0].Chegada) >= 30 && !PertoDeCidade(p);

    private void MoverPresas()
    {
        for (var i = 0; i < Presas.Count; i++)
        {
            var presa = Presas[i];
            var assustada = presa.Susto > 0;
            if (assustada) presa.Susto--;
            // o javali ferido fica e encara; o resto anda devagar, e o cervo assustado corre
            if (assustada && presa.Tipo == Caca.Javali) continue;
            if (!assustada && (Ciclo + i) % 4 != 0) continue;
            var p = presa.Posicao + Sortear();
            if (PodePastar(p) && !Presas.Any(o => o.Posicao == p)) presa.Posicao = p;
        }
    }

    /// <summary>
    /// Um explorador em cada quatro vira caçador na mata: vai atrás do bicho mais próximo, abate e leva a carne pra vila.
    /// Devolve falso quando não há o que caçar, e então ele segue a rotina de explorador.
    /// </summary>
    private bool Cacar(Habitante h, Andar andar)
    {
        if (h.Andar != 0 || h.Id % 4 != 0 || Presas.Count == 0) return false;

        // o javali revida: só se arrisca com ele quem está com a saúde boa
        var forte = h.Vida >= h.VidaMaxima * 0.7;
        Presa? alvo = null;
        var melhor = 90;
        foreach (var p in Presas)
        {
            if (p.Tipo == Caca.Javali && !forte) continue;
            var d = Distancia(h.Posicao, p.Posicao);
            if (d < melhor) { melhor = d; alvo = p; }
        }
        if (alvo is null) return false;

        var nome = alvo.Tipo == Caca.Cervo ? "um cervo" : "um javali";
        if (melhor > 1)
        {
            h.Acao = "caçando " + nome;
            if (_random.Next(6) == 0) { Passear(h, andar); return true; }
            var dx = alvo.Posicao.X - h.Posicao.X;
            var dy = alvo.Posicao.Y - h.Posicao.Y;
            var primeiro = Math.Abs(dx) >= Math.Abs(dy) ? new Posicao(Math.Sign(dx), 0) : new Posicao(0, Math.Sign(dy));
            var segundo = primeiro.X == 0 ? new Posicao(Math.Sign(dx), 0) : new Posicao(0, Math.Sign(dy));
            foreach (var passo in new[] { primeiro, segundo })
            {
                if (passo == default || !andar.Mapa.EhCaminhavel(h.Posicao + passo)) continue;
                IrPara(h, andar, h.Posicao + passo);
                return true;
            }
            Passear(h, andar);
            return true;
        }

        h.Acao = "abatendo " + nome;
        alvo.Vida -= 3 + h.Arma + h.Nivel / 2 + _random.Next(3);
        alvo.Susto = 8;
        if (alvo.Tipo == Caca.Javali && _random.Next(2) == 0)
        {
            h.Vida -= 3 + _random.Next(3);
            h.Ferimento = "ferido por um javali";
        }
        if (alvo.Vida > 0) return true;

        Presas.Remove(alvo);
        h.Carne += CarneDaPresa(alvo.Tipo);
        h.Voltando = true;
        GanharExperiencia(h, alvo.Tipo == Caca.Javali ? 3 : 1);
        if (++Cacadas % 15 == 0) Anotar($"Os caçadores já trouxeram {Cacadas} peças da mata.");
        return true;
    }
}
