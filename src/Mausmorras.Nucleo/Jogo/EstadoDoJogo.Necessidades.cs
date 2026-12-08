using Mausmorras.Nucleo.Entidades;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>Temperatura, fome, sono e recuperação a cada turno.</summary>
public sealed partial class EstadoDoJogo
{
    private void AtualizarTemperatura()
    {
        var ambienteBase = EhDia ? TemperaturaAmbienteDia : TemperaturaAmbienteNoite;

        for (var i = 0; i < _personagens.Count; i++)
        {
            var p = _personagens[i];
            if (p.Vida <= 0 || p.EstaEmExpedicao)
                continue;

            var ambiente = AmbienteEfetivo(p, ambienteBase);
            var mudanca = Math.Clamp(ambiente - p.Temperatura, -TaxaDeTrocaDeCalor, TaxaDeTrocaDeCalor);
            p.Temperatura += mudanca;

            if (p.Temperatura < TemperaturaCritica)
            {
                var vidaAntes = p.Vida;
                p.Vida = Math.Max(0, p.Vida - DanoPorTemperaturaCritica);
                if (vidaAntes > 0 && p.Vida == 0)
                {
                    AdicionarMensagem($"{NomeDoAtor(p)} morreu de frio.");
                    RegistrarTraumaPorMorte(p, "frio");
                }
            }
        }
    }

    // qual mapa vale pra esse personagem -- o selecionado pode estar num mapa diferente da vila
    // (masmorra), todo mundo mais sempre esta no mapa da vila
    private MapaDaMasmorra? MapaRelevantePara(Personagem p) => ReferenceEquals(p, Personagem) ? Mapa : _mapaDaVila;

    private int AmbienteEfetivo(Personagem p, int ambienteBase)
    {
        var mapaRelevante = MapaRelevantePara(p);
        if (mapaRelevante is null)
            return ambienteBase;

        if (EstaPertoDeFogueira(mapaRelevante, p.Posicao))
            return TemperaturaAmbienteFogueira;

        if (mapaRelevante[p.Posicao.X, p.Posicao.Y] is TipoDeCelula.PisoDaCasa or TipoDeCelula.Cama or TipoDeCelula.Bau)
            return TemperaturaAmbienteCasa;

        return ambienteBase;
    }

    private bool EstaPertoDeFogueira(MapaDaMasmorra mapa, Posicao p)
    {
        for (var dx = -RaioDaFogueira; dx <= RaioDaFogueira; dx++)
        {
            for (var dy = -RaioDaFogueira; dy <= RaioDaFogueira; dy++)
            {
                var x = p.X + dx;
                var y = p.Y + dy;
                if (mapa.DentroDosLimites(x, y) && mapa[x, y] == TipoDeCelula.Fogueira)
                    return true;
            }
        }

        return false;
    }

    private (double Fome, double Sono, double Temperatura) SeveridadesDe(Personagem p) => (
        (double)p.Fome / FomeMaxima,
        (double)p.Sono / SonoMaximo,
        Math.Clamp((double)(TemperaturaIdeal - p.Temperatura) / (TemperaturaIdeal - TemperaturaCritica), 0, 1));

    // fome/sono/temperatura todos confortaveis -- usado tanto pra elegibilidade de nascimento de
    // filho quanto pra regeneracao de vida (ver AtualizarRegeneracao)
    private bool EstaSeguro(Personagem p)
    {
        var (fomeSeveridade, sonoSeveridade, temperaturaSeveridade) = SeveridadesDe(p);

        return fomeSeveridade < LimiarFomeParaBuscarComida
            && sonoSeveridade < LimiarSonoParaDormir
            && temperaturaSeveridade < LimiarTemperaturaParaBuscarAbrigo;
    }

    // gateado por EstaNaVila -- sem isso, o jogador poderia se afastar de um monstro na masmorra
    // (fora do raio de deteccao) e regenerar de graca, sem gastar pocao, o que hoje nao existe
    private void AtualizarRegeneracao()
    {
        if (_turno % IntervaloDeRegeneracao != 0)
            return;

        foreach (var p in _personagens)
        {
            if (p.Vida <= 0 || p.Vida >= p.VidaMaxima || !EstaNaVila(p) || !EstaSeguro(p))
                continue;

            p.Vida = Math.Min(p.VidaMaxima, p.Vida + 1);
        }
    }

    // mesma condicao que AmbienteEfetivo usa pra decidir "perto de fogueira ou em casa" -- em vez
    // de duplicar a checagem, usa uma sentinela que nenhuma temperatura ambiente real assume: se
    // AmbienteEfetivo devolveu algo diferente da sentinela, foi porque uma das duas condicoes bateu
    private bool EstaProtegidoDoFrio(Personagem p) => AmbienteEfetivo(p, int.MinValue) != int.MinValue;

    private int AlivioDoSono(Personagem p) => EstaDescansando(p) ? (EhDia ? AlivioDoSonoDiurno : AlivioDoSonoNoturno) : 0;

    private bool EstaDescansando(Personagem p)
    {
        var mapaRelevante = MapaRelevantePara(p);
        return mapaRelevante is not null && mapaRelevante[p.Posicao.X, p.Posicao.Y] == TipoDeCelula.Cama;
    }

    private void AtualizarNecessidade(Func<Personagem, int> obter, Action<Personagem, int> definir, int maximo, int incremento, int dano, string mensagemNoMaximo, string mensagemDeMorte, string causaDeTrauma, Func<Personagem, int>? alivio = null, int minimo = 0, bool ignorarCriancas = false)
    {
        foreach (var p in _personagens)
        {
            if (p.Vida <= 0 || (ignorarCriancas && p.EhCrianca) || p.EstaEmExpedicao)
                continue;

            var valor = obter(p);

            if (valor < maximo)
            {
                var mudanca = incremento - (alivio?.Invoke(p) ?? 0);
                // o piso so vale quando o alivio de descanso ativo empurra a mudanca pra negativo --
                // sem essa condicao, alguem comecando do zero (recem-criado, nunca descansou) saltava
                // direto pro piso no primeiro turno, simulando cansaco que nunca foi acumulado. e o
                // piso nunca pode ser maior que o valor atual -- descansar so deve poder reduzir o
                // valor (ou deixar como esta), nunca empurrar pra cima quem ja estava abaixo dele
                var pisoEfetivo = mudanca < 0 ? Math.Min(minimo, valor) : 0;
                definir(p, Math.Clamp(valor + mudanca, pisoEfetivo, maximo));
                if (obter(p) == maximo)
                    AdicionarMensagem($"{NomeDoAtor(p)} {mensagemNoMaximo}.");
            }
            else
            {
                var vidaAntes = p.Vida;
                p.Vida = Math.Max(0, p.Vida - dano);
                if (vidaAntes > 0 && p.Vida == 0)
                {
                    AdicionarMensagem($"{NomeDoAtor(p)} {mensagemDeMorte}.");
                    RegistrarTraumaPorMorte(p, causaDeTrauma);
                }
            }
        }
    }
}
