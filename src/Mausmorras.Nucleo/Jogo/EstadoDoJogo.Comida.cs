using Mausmorras.Nucleo.Entidades;
using Mausmorras.Nucleo.Itens;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>Forragear, caçar e repartir comida.</summary>
public sealed partial class EstadoDoJogo
{
    // cobre tanto uma crianca faminta quanto um adulto com medo de morrer de fome -- ver
    // alguemPrecisandoDeComida em PensarPersonagensAutonomos
    private void TentarAjudarComFome(Personagem ajudante, Personagem alvo)
    {
        if (PrimeiraComida(ajudante) is not null)
        {
            if (EstaAdjacente(ajudante.Posicao, alvo.Posicao))
            {
                DarComida(ajudante, alvo);
                return;
            }

            var passoAteAlvo = Caminho.ProximoPasso(_mapaDaVila!, ajudante.Posicao, pos => pos == alvo.Posicao);
            if (passoAteAlvo is { } destinoAlvo)
                MoverPersonagemAutonomo(ajudante, destinoAlvo);
            return;
        }

        TentarForragearOuCacar(ajudante);
    }

    private void TentarResolverFome(Personagem p)
    {
        if (!ComerDaMochila(p))
            TentarForragearOuCacar(p);
    }

    // cauda comum de qualquer busca autonoma de comida (sozinho, ajudando outro, ou cacando
    // preventivamente): uma arvore frutifera bem do lado e mais segura que perseguir um bicho, entao
    // nao desvia o caminho pra ela, so aproveita se ja estiver por perto nesse exato momento. depois,
    // protecao contra frio tem prioridade (uma cacada pode levar pra longe de abrigo por muitos
    // turnos, e a temperatura despenca rapido demais pra reagir do zero). por fim, uma cacada nao
    // pode arrastar a pessoa pra tao longe de casa que a volta antes da noite vire inviavel --
    // melhor abandonar a comida da vez do que apostar a propria sobrevivencia
    private void TentarForragearOuCacar(Personagem p)
    {
        var plantacaoAdjacente = ProcurarPlantacaoAdjacente(p.Posicao);
        if (plantacaoAdjacente is { } plantacao)
        {
            ColherPlantacaoAutonomamente(p, plantacao);
            return;
        }

        var arvoreFrutiferaAdjacente = ProcurarArvoreFrutiferaAdjacente(p.Posicao);
        if (arvoreFrutiferaAdjacente is { } arvoreFruta)
        {
            ColherArvoreAutonomamente(p, arvoreFruta);
            return;
        }

        if (TentarProtegerDoFrioDuranteExpedicao(p))
            return;

        if (DistanteDemaisDaCasa(p))
        {
            TentarBuscarAbrigo(p);
            return;
        }

        var passo = EscolherBichoAlvo(p);
        if (passo is { } destino)
            MoverPersonagemAutonomo(p, destino);
    }

    // reserva o bicho perseguido pra evitar que dois famintos convirjam pro mesmo alvo -- sem limpeza
    // externa: revalidada a cada chamada (bicho cacado/sumiu de _bichos? escolhe outro automaticamente)
    private Posicao? EscolherBichoAlvo(Personagem p)
    {
        if (p.AlvoDeCaca is { } atual && _bichos.Contains(atual))
        {
            p.TurnoDoAlvoDeCaca = _turno;
            return Caminho.ProximoPasso(_mapaDaVila!, p.Posicao, pos => pos == atual.Posicao);
        }

        var reservadosPorOutros = _personagens
            .Where(o => !ReferenceEquals(o, p) && o.AlvoDeCaca is not null)
            .Select(o => o.AlvoDeCaca!)
            .ToHashSet();

        var passo = Caminho.ProximoPasso(_mapaDaVila!, p.Posicao,
            pos => _bichos.Any(b => b.Posicao == pos && !reservadosPorOutros.Contains(b)), out var destino);

        p.AlvoDeCaca = destino is { } d ? _bichos.FirstOrDefault(b => b.Posicao == d) : null;
        if (p.AlvoDeCaca is not null)
        {
            p.TurnoDoAlvoDeCaca = _turno;
            return passo;
        }

        // nenhum bicho livre em lugar nenhum do mapa -- em vez de ficar parado, tenta o ultimo
        // lugar que ja deu certo (na esperanca de outro ter nascido perto), sem se afastar demais
        if (p.LocalDeCacaConhecido is { } localConhecido)
        {
            if (DistanciaAte(p.Posicao, localConhecido) <= DistanciaMaximaEfetiva(p))
            {
                var passoConhecido = Caminho.ProximoPasso(_mapaDaVila!, p.Posicao, pos => pos == localConhecido);
                if (passoConhecido is not null)
                    return passoConhecido;
            }

            p.LocalDeCacaConhecido = null; // memoria nao levou a lugar nenhum -- descarta em vez de tentar de novo todo turno
        }

        return null;
    }

    private void TentarCacarPreventivamente(Personagem p)
    {
        // "previsao de futuro": nao basta cacar so pra si -- se ja tem comida de sobra (mais do
        // que o outro), vale mais repassar agora, enquanto o outro ainda nao esta com fome, do
        // que so ir empilhando na propria mochila. quem recebe e sempre quem tem MENOS comida
        // guardada no grupo inteiro, nao o primeiro adulto da lista -- com poucas pessoas isso
        // raramente importava, mas com o grupo maior um criterio posicional sempre repassava pro
        // mesmo indice baixo, deixando quem estava mais longe (indices altos) sem nunca receber nada
        var outro = _personagens
            .Where(o => !ReferenceEquals(o, p) && o.Vida > 0 && !o.EhCrianca && EstaNaVila(o))
            .OrderBy(o => ContarComida(o))
            .ThenByDescending(o => o.Fome)
            .FirstOrDefault();
        if (outro is not null && ContarComida(p) >= EstoqueDeComidaParaCompartilhar && ContarComida(p) > ContarComida(outro))
        {
            if (EstaAdjacente(p.Posicao, outro.Posicao))
            {
                DarComida(p, outro);
                return;
            }

            var passoAteOutro = Caminho.ProximoPasso(_mapaDaVila!, p.Posicao, pos => pos == outro.Posicao);
            if (passoAteOutro is { } destinoOutro)
            {
                MoverPersonagemAutonomo(p, destinoOutro);
                return;
            }
        }

        TentarForragearOuCacar(p);
    }

    private static Item? PrimeiraComida(Personagem p) => p.Mochila.FirstOrDefault(it => it.Tipo == TipoDeItem.Comida);

    private bool ComerDaMochila(Personagem p)
    {
        if (PrimeiraComida(p) is not { } comida)
            return false;

        ComerAlimento(p, comida);
        p.Mochila.Remove(comida);
        return true;
    }

    private static int ContarComida(Personagem p) => p.Mochila.Count(it => it.Tipo == TipoDeItem.Comida);

    private void DarComida(Personagem doador, Personagem receptor)
    {
        var comida = PrimeiraComida(doador);
        if (comida is null)
            return;

        doador.Mochila.Remove(comida);
        receptor.Mochila.Add(comida);
        AdicionarMensagem($"{NomeDoAtor(doador)} dá {comida.Nome} {ParaQuem(receptor)}.");
        FalarSobre(doador, "comida_dada");
    }

    private string ParaQuem(Personagem p) =>
        ReferenceEquals(p, Personagem) ? "para você" : $"para {p.Nome}";

    // ao contrario da fruta, a plantacao e colheita unica -- volta a ser Grama e precisa ser
    // replantada (ver TentarPlantar em EstadoDoJogo.Construcao.cs, so o jogador planta por enquanto)
    private void ColherPlantacaoAutonomamente(Personagem p, Posicao plantacao)
    {
        p.Mochila.Add(new Item("Vegetais", TipoDeItem.Comida, ValorDoVegetal));
        _mapaDaVila![plantacao.X, plantacao.Y] = TipoDeCelula.Grama;
        _proximaColheitaDisponivel.Remove(plantacao);
        AdicionarMensagem($"{NomeDoAtor(p)} colhe a plantação e ganha vegetais.");
        FalarSobre(p, "plantio");
    }

    private void VerificarCacaEncontros()
    {
        for (var i = _bichos.Count - 1; i >= 0; i--)
        {
            var bicho = _bichos[i];
            var cacador = _personagens.FirstOrDefault(p => p.Vida > 0 && EstaNaVila(p) && p.Posicao == bicho.Posicao);
            if (cacador is null)
                continue;

            cacador.LocalDeCacaConhecido = bicho.Posicao;
            _bichos.RemoveAt(i);
            cacador.Mochila.Add(new Item("Carne", TipoDeItem.Comida, ValorDaCarne));
            AdicionarMensagem($"{NomeDoAtor(cacador)} caça um animal e ganha carne.");
            FalarSobre(cacador, "caca");
        }
    }
}
