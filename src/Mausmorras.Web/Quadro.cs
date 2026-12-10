using Mausmorras.Web.Simulacao;

namespace Mausmorras.Web;

/// <summary>O que vai pela rede: uma fotografia do mundo, do ponto de vista de um andar.</summary>
static class Quadro
{
    /// <summary>O lobo alfa não é uma espécie: vai pela rede como variante. Ids de variante começam em 100 (a espécie é o número do enum Especie).</summary>
    public const int VarianteAlfa = 100;

    public static object De(Mundo mundo, int andar, byte[]? celulas, int velocidade, bool completo = true, int[]? mudancas = null)
    {
        var a = mundo.Andares[Math.Clamp(andar, 0, mundo.Andares.Count - 1)];
        return new
        {
            andar,
            largura = a.Mapa.Largura,
            altura = a.Mapa.Altura,
            chegada = new[] { a.Chegada.X, a.Chegada.Y },
            mapa = celulas is null ? null : Convert.ToBase64String(celulas),
            completo,
            mudancas, // pares índice/valor das células que mudaram, no lugar do mapa inteiro
            // as bocas das masmorras, pra tela escrever o nome de cada uma
            lugares = mundo.Andares[0].Descidas
                .Select(d => new { x = d.Key.X, y = d.Key.Y, nome = "Masmorra " + mundo.Andares[d.Value].Nome[..1] }).ToArray(),
            velocidade,
            decisao = mundo.DecisaoPendente is { } d
                ? new { d.Id, d.Titulo, d.Texto, d.Aceitar, d.Recusar, resta = Math.Max(0, 100 * (d.Prazo - mundo.Ciclo) / Mundo.PrazoDaDecisao) }
                : null,
            dia = mundo.Dia,
            noite = mundo.Noite,
            clima = mundo.Clima,
            estacao = mundo.Estacao.ToString(),
            era = mundo.Era,
            proximaObra = mundo.ProximaObra,
            casasDePedra = mundo.CasasDePedra,
            foco = mundo.Foco,
            decreto = mundo.Decreto,
            decretos = Mundo.Decretos,
            decretosTexto = Mundo.DescricaoDosDecretos,
            focos = Mundo.Focos,
            arena = mundo.TemArena,
            mercado = mundo.TemMercado,
            vivos = mundo.Habitantes.Count,
            criancas = mundo.Habitantes.Count(h => h.Crianca),
            guerreiras = mundo.Habitantes.Count(h => h.Oficio == Oficio.Guerreira),
            expedicao = mundo.Habitantes.Count(h => h.Expedicao),
            comida = mundo.Comida,
            madeira = mundo.Madeira,
            tesouro = mundo.Tesouro,
            tesouroHoje = mundo.TesouroHoje,
            reservaDoTesouro = mundo.ReservaAutomatica,
            casas = mundo.Casas,
            lavouras = mundo.Lavouras,
            torres = mundo.Torres,
            mortes = mundo.Mortes,
            abates = mundo.Abates,
            invasoes = mundo.Invasoes,
            invasores = mundo.Monstros[0].Count(m => m.Invasor),
            chefes = mundo.ChefesAbatidos,
            ameaca = Math.Round(mundo.Ameaca, 1),
            andares = mundo.Andares.Select(x => new
            {
                x.Nome,
                gente = mundo.Habitantes.Count(h => h.Andar == x.Indice),
                explorado = 100 * x.TotalExplorado / x.TotalCaminhavel
            }).ToArray(),
            // quadro leve: só o que se mexe; o resto (nome, vida, ação...) vai uma vez por segundo
            habitantes = !completo ? mundo.Habitantes.Select(h => (object)new[] { h.Id, (int)h.Oficio, (h.Crianca ? 1 : 0) | (h.Expedicao ? 2 : 0), h.Andar, h.Posicao.X, h.Posicao.Y }).ToArray()
            : mundo.Habitantes.Select(h => (object)new
            {
                h.Id, nome = h.NomeCompleto, oficio = (int)h.Oficio, h.Crianca, h.Expedicao, h.Andar,
                x = h.Posicao.X, y = h.Posicao.Y,
                idade = mundo.IdadeDe(h), h.Nivel, h.Titulo, h.Chefes, h.Vida, h.VidaMaxima, h.Arma, h.Armadura, fome = (int)h.Fome, h.Acao,
                parentes = Parentes(mundo, h),
                pagina = mundo.PaginaDe(h)
            }).ToArray(),
            monstros = mundo.Monstros[andar]
                .Where(m => a.Mapa.FoiExplorada(m.Posicao.X, m.Posicao.Y))
                .Select(m => new[] { m.Posicao.X, m.Posicao.Y, m.EhAlfa ? VarianteAlfa : (int)m.Especie, m.Lado, m.VidaMaxima > 0 ? Math.Clamp(m.Vida * 100 / m.VidaMaxima, 0, 100) : 100 }).ToArray(),
            // clarões e setas da luta: id, x, y, tipo, direção; a tela mostra cada id uma vez, por menos de um segundo
            efeitos = mundo.Efeitos.Where(e => e.Andar == andar && e.Ate >= mundo.Ciclo).Select(e => new[] { e.Id, e.X, e.Y, e.Tipo, e.Dx, e.Dy }).ToArray(),
            memoria = mundo.Memoria,
            chefesVivos = mundo.Monstros.SelectMany((lista, n) => lista.Where(m => m.EhChefe).Select(m => new
            {
                nome = m.Especie == Especie.Dragao ? "Dragão" : m.Especie == Especie.Gigante ? "Gigante" : m.Especie == Especie.Colosso ? "Colosso" : m.Especie == Especie.Tita ? "Titã" : "Wyvern",
                andar = n, onde = n == 0 ? "mata" : "caverna " + mundo.Andares[n].Nome,
                x = m.Posicao.X + m.Lado / 2, y = m.Posicao.Y + m.Lado / 2, vida = Math.Max(0, m.Vida), vidaMaxima = Math.Max(m.VidaMaxima, m.Vida)
            })).OrderBy(c => c.nome == "Dragão" ? 0 : c.nome == "Wyvern" ? 1 : 2).ThenBy(c => (double)c.vida / c.vidaMaxima).Take(8).ToArray(),
            expedicaoTotal = mundo.Habitantes.Count(h => h.Expedicao),
            expedicaoAndar = mundo.Habitantes.FirstOrDefault(h => h.Expedicao)?.AndarDaExpedicao ?? -1,
            capita = mundo.Capita is { } cap ? new { cap.Id, nome = cap.NomeCompleto } : null,
            furiaAcesa = mundo.Habitantes.Any(h => h.Expedicao && h.FuriaAte > mundo.Ciclo),
            cidades = mundo.Cidades.Select(c => new { c.Nome, c.X, c.Y, c.Gente, estagio = Mundo.Estagios[c.Estagio] }).ToArray(),
            caravanas = mundo.Caravanas.Select(v => new[] { v.Posicao.X, v.Posicao.Y }).ToArray(),
            pieres = mundo.Pieres,
            presas = andar != 0 ? Array.Empty<int[]>() : mundo.Presas
                .Where(p => a.Mapa.FoiExplorada(p.Posicao.X, p.Posicao.Y))
                .Select(p => new[] { p.Posicao.X, p.Posicao.Y, (int)p.Tipo })
                .Concat(mundo.Brejeiros
                    .Where(b => a.Mapa.FoiExplorada(b.Posicao.X, b.Posicao.Y))
                    .Select(b => new[] { b.Posicao.X, b.Posicao.Y, 2 + (int)b.Tipo })).ToArray(),
            cronica = mundo.Cronica.Reverse().Select(texto => new { texto, onde = mundo.OndeFoi(texto) }).ToArray(),
            diplomacia = mundo.Cidades.Select(c => new { c.Nome, c.Aliada, rancor = c.RancorAte > mundo.Ciclo, pronta = mundo.Ciclo >= c.ProximaDiplomacia }).ToArray(),
            bencaoPronta = mundo.BencaoPronta,
            reforcadas = mundo.Reforcadas.Select(p => new[] { p.X, p.Y }).ToArray(),
            festa = mundo.EmFesta ? Mundo.NomesDasFestas[mundo.FestaTipo] : null,
            pesquisas = Mundo.Pesquisas.Select((p, i) => new { p.Nome, p.Efeito, p.Madeira, p.Tesouro, p.Dias, pronta = mundo.Pesquisado(i) }).ToArray(),
            pesquisaAtual = mundo.PesquisaAtual,
            pesquisaRestam = mundo.PesquisaAtual < 0 ? 0 : (int)Math.Ceiling((mundo.PesquisaPronta - mundo.Ciclo) / (double)Mundo.CiclosPorDia),
            guerra = mundo.GuerraAtual is { } gu ? new { gu.A, gu.B, gu.Apoio, restam = (int)Math.Ceiling((gu.Fim - mundo.Ciclo) / (double)Mundo.CiclosPorDia) } : null,
            missao = mundo.MissaoAtual is { } mi ? new { mi.Tipo, nome = Mundo.NomesDasMissoes[mi.Tipo], mi.X, mi.Y, enviada = mi.Grupo.Count > 0 } : null,
            guerrasVividas = mundo.GuerrasVividas,
            missoesCumpridas = mundo.MissoesCumpridas,
            historia = completo ? mundo.Historia.Select(r => new[] { (int)r.Dia, r.Gente, r.Comida, r.Madeira, r.Tesouro, r.Entrou, r.Saiu }).ToArray() : null,
            livros = mundo.Livros,
            evento = mundo.EventoAtivo ? new { tipo = mundo.EventoTipo, nome = mundo.NomeDoEvento, restam = mundo.EventoRestam, onda = mundo.EventoOnda, ondas = mundo.OndasDoEvento } : null,
            prestigio = mundo.Prestigio
        };
    }

    // um byte por célula; 255 = ainda não explorada
    public static byte[] Celulas(Mundo mundo, int andar)
    {
        var a = mundo.Andares[Math.Clamp(andar, 0, mundo.Andares.Count - 1)];
        return Celulas(a);
    }

    private static byte[] Celulas(Andar andar)
    {
        int largura = andar.Mapa.Largura, altura = andar.Mapa.Altura;
        var celulas = new byte[largura * altura];
        for (var y = 0; y < altura; y++)
            for (var x = 0; x < largura; x++)
                celulas[y * largura + x] = andar.Mapa.FoiExplorada(x, y) ? (byte)andar.Mapa[x, y] : (byte)255;
        return celulas;
    }

    // mãe, pai, cônjuge, rival e filhos de alguém; parente que já morreu aparece como "(falecido)"
    private static object Parentes(Mundo mundo, Habitante h)
    {
        string? Nome(int id) => id == 0 ? null : mundo.Parente(id)?.NomeCompleto ?? "(falecido)";
        return new
        {
            mae = Nome(h.MaeId), pai = Nome(h.PaiId), conjuge = Nome(h.ConjugeId), rival = Nome(h.RivalId),
            filhos = mundo.Habitantes.Where(f => f.MaeId == h.Id || f.PaiId == h.Id).Select(f => f.Nome).ToArray()
        };
    }
}
