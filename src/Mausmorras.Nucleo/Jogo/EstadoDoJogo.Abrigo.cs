using Mausmorras.Nucleo.Entidades;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>Fugir do frio, voltar pra casa e dormir.</summary>
public sealed partial class EstadoDoJogo
{
    // extraido de TentarResolverFome -- qualquer expedicao que possa levar pra longe de casa por
    // muitos turnos (cacada, cacada preventiva, busca de comida pra crianca) precisa da MESMA rede
    // de seguranca, senao a pessoa so descobre que esta desprotegida quando ja e tarde demais
    // agora que existem varias casas espalhadas (uma por casal), nao ha mais um unico ponto fixo
    // de "casa" pra comparar distancia -- procura o abrigo mais proximo de verdade a cada checagem
    private bool DistanteDemaisDaCasa(Personagem p)
    {
        if (_mapaDaVila is null)
            return false;

        var distanciaMinima = int.MaxValue;
        for (var x = 0; x < _mapaDaVila.Largura; x++)
        {
            for (var y = 0; y < _mapaDaVila.Altura; y++)
            {
                if (_mapaDaVila[x, y] is not (TipoDeCelula.PisoDaCasa or TipoDeCelula.Cama or TipoDeCelula.Bau))
                    continue;

                var distancia = DistanciaAte(p.Posicao, new Posicao(x, y));
                if (distancia < distanciaMinima)
                    distanciaMinima = distancia;
            }
        }

        return distanciaMinima != int.MaxValue && distanciaMinima > DistanciaMaximaEfetiva(p);
    }

    private bool TentarProtegerDoFrioDuranteExpedicao(Personagem p)
    {
        if (p.Temperatura > TemperaturaParaFogueiraDuranteACaca || EstaProtegidoDoFrio(p))
            return false;

        if (Madeira >= CustoDaFogueira)
        {
            if (ConstruirFogueiraSePossivel(p))
                return true;
        }
        else
        {
            var arvoreAdjacente = ProcurarArvoreAdjacente(p.Posicao);
            if (arvoreAdjacente is { } arvore)
            {
                ColherArvoreAutonomamente(p, arvore);
                return true;
            }

            var passoParaArvore = EscolherArvoreAlvo(p, EhArvoreColhivel);
            if (passoParaArvore is { } destinoArvore)
            {
                MoverPersonagemAutonomo(p, destinoArvore);
                return true;
            }
        }

        return false;
    }

    // "abrigo" pra fins de busca de caminho -- compartilhado entre TentarBuscarAbrigo (adulto foge
    // do frio) e TentarResgatarCriancaDoFrio (adulto leva crianca pro abrigo mais proximo)
    private bool EhAbrigo(Posicao pos) =>
        _mapaDaVila![pos.X, pos.Y] == TipoDeCelula.PisoDaCasa || EstaPertoDeFogueira(_mapaDaVila, pos);

    private void TentarBuscarAbrigo(Personagem p)
    {
        if (EstaProtegidoDoFrio(p))
            return;

        // uma caminhada longa demais ate o abrigo mais proximo pode nunca terminar a tempo -- se tem
        // (ou consegue) madeira, uma fogueira bem onde a pessoa esta e sempre mais segura e mais
        // rapida do que apostar numa volta pra casa, entao vira a resposta padrao ao frio, nao um
        // ultimo recurso; a casa/vila tem varias fogueiras espalhadas com o tempo por causa disso.
        // mesma rede de seguranca usada durante cacadas/coletas (TentarProtegerDoFrioDuranteExpedicao)
        // -- sem ela, ficar sem madeira no estoque no momento errado deixava a unica opcao ser andar,
        // e uma casa longe demais podia nunca ser alcancada a tempo
        if (TentarProtegerDoFrioDuranteExpedicao(p))
            return;

        var passo = Caminho.ProximoPasso(_mapaDaVila!, p.Posicao, EhAbrigo);
        if (passo is { } destino)
            MoverPersonagemAutonomo(p, destino);
    }

    private void TentarDormir(Personagem p)
    {
        var passo = Caminho.ProximoPasso(_mapaDaVila!, p.Posicao, pos => _mapaDaVila![pos.X, pos.Y] == TipoDeCelula.Cama);
        if (passo is { } destino)
            MoverPersonagemAutonomo(p, destino);
    }
}
