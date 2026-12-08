using Mausmorras.Nucleo.Entidades;
using Mausmorras.Nucleo.Itens;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Jogo;

/// <summary>Madeira, construções, fogueiras e expedições autônomas.</summary>
public sealed partial class EstadoDoJogo
{
    // analogo pra arvore -- ehColhivel varia por chamador (madeira comum+frutifera vs so frutifera),
    // entao fica parametrizado em vez de fixar um criterio so
    private Posicao? EscolherArvoreAlvo(Personagem p, Func<Posicao, bool> ehColhivel)
    {
        if (p.AlvoDeColeta is { } atual && ehColhivel(atual))
        {
            p.TurnoDoAlvoDeColeta = _turno;
            return Caminho.ProximoPasso(_mapaDaVila!, p.Posicao, pos => EstaAdjacente(pos, atual));
        }

        var reservadasPorOutros = _personagens
            .Where(o => !ReferenceEquals(o, p) && o.AlvoDeColeta is not null)
            .Select(o => o.AlvoDeColeta!.Value)
            .ToHashSet();

        // a arvore em si nunca e caminhavel (bloqueia passagem), entao o BFS so pode mirar numa
        // celula ANDAVEL adjacente a ela -- o predicado busca essa vizinhanca, e o alvo reservado
        // fica sendo a arvore encontrada, nao a celula andavel usada pra chegar la
        Posicao? arvoreAlvo = null;
        var passo = Caminho.ProximoPasso(_mapaDaVila!, p.Posicao, pos =>
        {
            foreach (var d in Direcoes)
            {
                var vizinho = pos + d;
                if (!_mapaDaVila!.DentroDosLimites(vizinho.X, vizinho.Y) || !ehColhivel(vizinho) || reservadasPorOutros.Contains(vizinho))
                    continue;

                arvoreAlvo = vizinho;
                return true;
            }

            return false;
        });

        p.AlvoDeColeta = arvoreAlvo;
        if (p.AlvoDeColeta is not null)
        {
            p.TurnoDoAlvoDeColeta = _turno;
            return passo;
        }

        // nenhuma arvore livre em lugar nenhum do mapa -- tenta a ultima que ja deu certo, se ainda
        // for colhivel (diferente do bicho, aqui da pra checar a validade exata antes de andar ate la)
        if (p.LocalDeColetaConhecido is { } localConhecido)
        {
            if (ehColhivel(localConhecido) && DistanciaAte(p.Posicao, localConhecido) <= DistanciaMaximaEfetiva(p))
            {
                var passoConhecido = Caminho.ProximoPasso(_mapaDaVila!, p.Posicao, pos => EstaAdjacente(pos, localConhecido));
                if (passoConhecido is not null)
                    return passoConhecido;
            }

            p.LocalDeColetaConhecido = null; // memoria nao levou a lugar nenhum -- descarta em vez de tentar de novo todo turno
        }

        return null;
    }

    private void TentarObterMadeira(Personagem p, int custoNecessario, Action<Personagem> construir)
    {
        if (Madeira >= custoNecessario)
        {
            construir(p);
            return;
        }

        var arvoreAdjacente = ProcurarArvoreAdjacente(p.Posicao);
        if (arvoreAdjacente is { } arvore)
        {
            ColherArvoreAutonomamente(p, arvore);
            return;
        }

        var passo = EscolherArvoreAlvo(p, EhArvoreColhivel);
        if (passo is { } destino)
            MoverPersonagemAutonomo(p, destino);
    }

    private Posicao? ProcurarArvoreAdjacente(Posicao pos) => ProcurarCelulaAdjacenteQueSatisfaz(pos, EhArvoreColhivel);

    private Posicao? ProcurarArvoreFrutiferaAdjacente(Posicao pos) =>
        ProcurarCelulaAdjacenteQueSatisfaz(pos, v => _mapaDaVila![v.X, v.Y] == TipoDeCelula.ArvoreFrutifera && PodeColher(v));

    private Posicao? ProcurarPlantacaoAdjacente(Posicao pos) =>
        ProcurarCelulaAdjacenteQueSatisfaz(pos, v => _mapaDaVila![v.X, v.Y] == TipoDeCelula.Plantacao && PodeColher(v));

    private Posicao? ProcurarCelulaAdjacenteQueSatisfaz(Posicao pos, Func<Posicao, bool> predicado)
    {
        foreach (var d in Direcoes)
        {
            var vizinho = pos + d;
            if (_mapaDaVila!.DentroDosLimites(vizinho.X, vizinho.Y) && predicado(vizinho))
                return vizinho;
        }

        return null;
    }

    private bool EhArvoreColhivel(Posicao pos)
    {
        var tipo = _mapaDaVila![pos.X, pos.Y];
        if (tipo == TipoDeCelula.Arvore)
            return true;

        return tipo == TipoDeCelula.ArvoreFrutifera && PodeColher(pos);
    }

    private bool PodeColher(Posicao posicao) =>
        !_proximaColheitaDisponivel.TryGetValue(posicao, out var turnoDisponivel) || _turno >= turnoDisponivel;

    private void ColherArvoreAutonomamente(Personagem p, Posicao arvore)
    {
        p.LocalDeColetaConhecido = arvore;

        if (_mapaDaVila![arvore.X, arvore.Y] == TipoDeCelula.ArvoreFrutifera)
        {
            Madeira += MadeiraPorArvoreFrutifera;
            p.Mochila.Add(new Item("Fruta", TipoDeItem.Comida, ValorDaFruta));
            _proximaColheitaDisponivel[arvore] = _turno + TurnosDeRegrowthDaFruta;
            AdicionarMensagem($"{NomeDoAtor(p)} colhe frutas e ganha {MadeiraPorArvoreFrutifera} de madeira.");
            FalarSobre(p, "fruta");
            return;
        }

        _mapaDaVila[arvore.X, arvore.Y] = TipoDeCelula.Grama;
        Madeira += MadeiraPorArvore;
        AdicionarMensagem($"{NomeDoAtor(p)} corta uma árvore e ganha {MadeiraPorArvore} de madeira.");
        FalarSobre(p, "madeira");
    }

    private void TentarConstruirAutonomamente(Personagem p)
    {
        foreach (var direcao in Direcoes)
        {
            var area = CalcularAreaDaCasa(p.Posicao, direcao);
            var portaExterna = CalcularPosicaoNaDirecao(p.Posicao, direcao, 1);
            var portaNaParede = CalcularPosicaoNaDirecao(p.Posicao, direcao, DistanciaDaCasaAoPersonagem);

            if (!AreaLivreParaConstrucao(_mapaDaVila!, area) || !TerrenoConstruivel(_mapaDaVila!, portaExterna) || !AreaLivreDePersonagens(area, portaExterna, p))
                continue;

            ConstruirCasa(_mapaDaVila!, area, portaNaParede, portaExterna);
            Madeira -= CustoDaCasa;
            AdicionarMensagem($"{NomeDoAtor(p)} constrói uma casa.");
            FalarSobre(p, "casa");
            return;
        }
    }

    private void TentarConstruirFogueiraAutonomamente(Personagem p) => ConstruirFogueiraSePossivel(p);

    private bool ConstruirFogueiraSePossivel(Personagem p)
    {
        foreach (var direcao in Direcoes)
        {
            var posicao = CalcularPosicaoNaDirecao(p.Posicao, direcao, 1);
            if (!TerrenoConstruivelParaFogueira(_mapaDaVila!, posicao) || PosicaoOcupadaPorOutroPersonagem(posicao, p))
                continue;

            ConstruirFogueira(_mapaDaVila!, posicao);
            Madeira -= CustoDaFogueira;
            AdicionarMensagem($"{NomeDoAtor(p)} acende uma fogueira.");
            FalarSobre(p, "fogueira");
            return true;
        }

        return false;
    }

    private void AtualizarFogueiras()
    {
        for (var i = _fogueirasAtivas.Count - 1; i >= 0; i--)
        {
            if (_turno < _fogueirasAtivas[i].TurnoDeExpiracao)
                continue;

            var posicao = _fogueirasAtivas[i].Posicao;
            _fogueirasAtivas.RemoveAt(i);

            if (_mapaDaVila is not null && _mapaDaVila[posicao.X, posicao.Y] == TipoDeCelula.Fogueira)
                _mapaDaVila[posicao.X, posicao.Y] = TipoDeCelula.Chao;

            AdicionarMensagem("Uma fogueira se apaga.");
        }
    }

    // nivel de colonia, nao gasta o turno de ninguem -- roda ANTES da decisao de despachar
    // expedicao, entao se a conversao sozinha ja resolve a escassez de madeira, ninguem precisa
    // arriscar a viagem nesse turno
    private void TentarConverterOuroEmMadeiraSeNecessario()
    {
        if (Madeira >= CustoDaCasa || Ouro < CustoDeOuroPorConversao)
            return;

        Ouro -= CustoDeOuroPorConversao;
        Madeira += MadeiraPorConversaoDeOuro;
        AdicionarMensagem($"A vila troca {CustoDeOuroPorConversao} de ouro por {MadeiraPorConversaoDeOuro} de madeira.");
    }

    private void IniciarExpedicaoAutonoma(Personagem p)
    {
        p.TurnoDeRetornoDaExpedicao = _turno + _random.Next(DuracaoMinimaDeExpedicao, DuracaoMaximaDeExpedicao + 1);
        AdicionarMensagem($"{NomeDoAtor(p)} parte em uma expedição à masmorra em busca de recursos.");
        FalarSobre(p, "expedicao");
    }

    // expedicao autonoma e abstraida (nao simula a masmorra celula-a-celula, so sorteia o
    // resultado na volta) -- ver contexto no plano: o sistema de combate/movimento da masmorra e
    // hardcoded no personagem controlado, reescrever isso pra suportar NPCs esta fora de proporcao
    private void ResolverExpedicoesAutonomas()
    {
        foreach (var p in _personagens)
        {
            if (p.TurnoDeRetornoDaExpedicao is not { } turnoDeRetorno || _turno < turnoDeRetorno)
                continue;

            p.TurnoDeRetornoDaExpedicao = null;

            if (_random.NextDouble() < ChanceDeExpedicaoPerigosa)
            {
                var vidaAntes = p.Vida;
                p.Vida = Math.Max(0, p.Vida - DanoDeExpedicaoPerigosa);
                if (vidaAntes > 0 && p.Vida == 0)
                {
                    AdicionarMensagem($"{NomeDoAtor(p)} não resiste aos perigos da masmorra e morre na expedição.");
                    RegistrarTraumaPorMorte(p, "expedicao");
                    continue;
                }

                AdicionarMensagem($"{NomeDoAtor(p)} volta ferido da expedição, mas traz recursos.");
            }

            var madeiraGanha = _random.Next(MadeiraMinimaDeExpedicao, MadeiraMaximaDeExpedicao + 1);
            Madeira += madeiraGanha;
            AdicionarMensagem($"{NomeDoAtor(p)} volta da masmorra com {madeiraGanha} de madeira.");
        }
    }

    private void RegenerarArvores()
    {
        if (_mapaDaVila is null)
            return;

        for (var x = 0; x < _mapaDaVila.Largura; x++)
        {
            for (var y = 0; y < _mapaDaVila.Altura; y++)
            {
                if (_mapaDaVila[x, y] == TipoDeCelula.Grama && _random.NextDouble() < ChanceDeRebrotaPorCelula)
                    _mapaDaVila[x, y] = _random.NextDouble() < ChanceDeArvoreFrutiferaAoRebrotar ? TipoDeCelula.ArvoreFrutifera : TipoDeCelula.Arvore;
            }
        }
    }
}
