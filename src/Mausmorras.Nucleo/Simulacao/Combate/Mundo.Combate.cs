using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Lutas, monstros, invasões, desabamentos e a expedição ao dragão.</summary>
public sealed partial class Mundo
{
    public int Invasoes { get; private set; }
    public int ChefesAbatidos { get; private set; }

    /// <summary>
    /// Quanto os monstros novos são mais fortes que os do começo. Segue o nível médio dos adultos: uma vila
    /// veterana atrai coisa pior, e uma vila dizimada, cheia de novatos, ganha uma trégua.
    /// </summary>
    public double Ameaca => Math.Max(1, Habitantes.Where(h => !h.Crianca).Select(h => h.Nivel).DefaultIfEmpty(1).Average() / NiveisPorAmeaca);
    // pro balanço da manhã seguinte; não vai pro save, então um reinício no meio da noite só perde o aviso
    private int? _mortesNaVespera;
    public bool TemDragaoVivo => Monstros[_andarDoDragao].Any(m => m.Especie == Especie.Dragao);

    internal void Lutar(Habitante h, Monstro m)
    {
        h.Acao = $"lutando contra {m.Nome}";
        if (LutaDinamica && ManobrarNaLuta(h, m)) return;
        Ferir(h, m, CalcularGolpe(h));
    }

    internal int CalcularGolpe(Habitante h)
    {
        var golpe = _random.Next(2, 6) + h.Nivel + h.Arma * 2 + (h.Oficio == Oficio.Guerreira ? 5 : 0) + BonusDoAcoNoGolpe(h);
        if (Decreto == 1) golpe = golpe * 85 / 100;
        if (h.Expedicao && CapitaLidera) golpe = golpe * 115 / 100 + (h.Id == CapitaId ? 3 : 0);
        golpe = GolpeComHumor(h, golpe);
        return h.FuriaAte > Ciclo ? golpe * 3 / 2 : golpe;
    }

    /// <summary>Tira vida do monstro; se ele cai, dá o prêmio. Devolve se morreu.</summary>
    private bool Ferir(Habitante h, Monstro m, int dano)
    {
        m.Vida -= dano;
        if (m.Vida > 0) return false;

        Monstros[h.Andar].Remove(m);
        Abates++;
        DeixarCorpo(h.Andar, m);
        h.Carga += m.EhChefe ? 100 : m.EhZumbi ? 2 : 1;
        // o saque do zumbi vale mais que o do monstro vivo: o dobro da carga e um pouco de ouro e ossos
        if (m.EhZumbi) Ganhar(Fonte.Saque, 4 + 2 * ExperienciaDe(m.Original));
        if (BiomaDaEspecie(m.Especie) is { } bioma) SaquearDoBioma(h, m, bioma);
        if (EventoAtivo) SaquearDoEvento(h, m);
        if (m.EhChefe) AbaterChefe(h, m);
        if (m.Especie == Especie.Mago) DerrubarMago(m, h.NomeCompleto, Em(h));
        GanharExperiencia(h, m.EhZumbi ? ExperienciaDe(m.Original) : m.Especie == Especie.Mago ? 6 : ExperienciaDe(m.Especie));
        return true;
    }

    private void GanharExperiencia(Habitante h, int pontos)
    {
        if (TemBiblioteca) pontos += (pontos + 1) / 2;
        pontos = AjustarPorHumor(h, pontos);
        h.Experiencia += pontos;
        if (h.Experiencia < h.Nivel * 4) return;
        h.Experiencia = 0;
        h.Nivel++;
        h.Vida = h.VidaMaxima;
        if (h.Nivel % 25 == 0) Anotar($"{h.NomeCompleto} vira lenda: nível {h.Nivel}.", Em(h));
    }

    internal void MoverMonstros(int n)
    {
        if (Monstros[n].Count == 0) return;
        if (n == 0) ManterBandos();
        var andar = Andares[n];
        // as presas num índice de blocos de 32x32: um monstro só olha os blocos em volta (o faro dele não passa de 20)
        var blocos = new Dictionary<int, List<Habitante>>();
        foreach (var h in Habitantes)
            if (h.Andar == n && h.Vida > 0)
            {
                var chave = (h.Posicao.Y >> 5) * 4096 + (h.Posicao.X >> 5);
                if (!blocos.TryGetValue(chave, out var lista)) blocos[chave] = lista = new List<Habitante>();
                lista.Add(h);
            }

        foreach (var m in Monstros[n])
        {
            if (m.EhZumbi && ZumbiLento(m)) continue;
            if (m.Especie == Especie.Unicornio) { PassearUnicornio(m, andar, blocos); continue; }
            Habitante? presa = null;
            var melhor = int.MaxValue;
            int bx = m.Posicao.X >> 5, by = m.Posicao.Y >> 5;
            for (var j = by - 1; j <= by + 1; j++)
                for (var i = bx - 1; i <= bx + 1; i++)
                    if (blocos.TryGetValue(j * 4096 + i, out var vizinhos))
                        foreach (var h in vizinhos)
                        {
                            var d = m.DistanciaAte(h.Posicao);
                            if (d < melhor) { melhor = d; presa = h; }
                        }
            var distancia = presa is null ? int.MaxValue : m.DistanciaAte(presa.Posicao);

            if (n == 0 && m.Especie == Especie.Lobo && ComportarLobo(m, presa, distancia, andar, blocos)) continue;

            if (distancia <= 1)
            {
                if (_random.Next(2) == 0 && !TentarEsquivar(m, presa!))
                {
                    presa!.Vida -= DanoNoHabitante(m, presa);
                    presa.Ferimento = m.Especie == Especie.Dragao ? "nas garras do DRAGÃO" : $"nas garras de {m.Nome}";
                    if (n == 0) SoprarFogo(m, presa.Posicao);
                }
                continue;
            }
            if (_random.Next(3) == 0) continue;

            if (m.Lado > 1) { AndarGrande(m, presa, distancia, n, andar); continue; }

            Posicao destino;
            if (distancia <= m.Faro)
            {
                int dx = Math.Sign(presa!.Posicao.X - m.Posicao.X), dy = Math.Sign(presa.Posicao.Y - m.Posicao.Y);
                destino = m.Posicao + (dx != 0 && (dy == 0 || _random.Next(2) == 0) ? new Posicao(dx, 0) : new Posicao(0, dy));
            }
            else if (m.EhZumbi && PassoParaOMago(m, n) is { } rumo) destino = rumo;
            else if (m.Invasor) destino = andar.Passo(Alvo.Subir, m.Posicao, _random) ?? m.Posicao + Sortear();
            else
            {
                destino = m.Posicao + Sortear();
                // os da mata não chegam perto da vila por conta própria
                if (n == 0 && m.EhSelvagem && (Distancia(destino, andar.Chegada) < 42 || PertoDeCidade(destino))) continue;
            }

            // a criatura de um bioma não sai dele (nem atrás de uma presa)
            if (n == 0 && BiomaDaEspecie(m.Especie) is { } dele && !ChaoDoBioma(dele, andar.Mapa[destino.X, destino.Y])) continue;
            if (andar.Mapa.EhCaminhavel(destino) && (n == 0 || destino != andar.Chegada)) m.Posicao = destino;
        }
    }

    private int DanoNoHabitante(Monstro m, Habitante h)
    {
        var dano = Math.Max(1, _random.Next(m.Forca / 2, m.Forca + 1) - (h.Oficio == Oficio.Guerreira ? 3 : 0) - h.Armadura - BonusDoAcoNaDefesa(h));
        dano = DanoDeInvasorNaVila(m, h, dano);
        return h.FuriaAte > Ciclo ? Math.Max(1, dano * 2 / 3) : dano;
    }

    // --- eventos ------------------------------------------------------------------------------

    private void Invadir()
    {
        Invasoes++;
        var vila = Andares[0];
        var bocas = vila.Descidas.Keys.ToList();
        // a primeira invasão de cada inverno é a grande: o dobro de gente e um gigante à frente
        var horda = Estacao == Estacao.Inverno && Dia % DiasPorEstacao == 2;
        var ameaca = Ameaca;
        var quantos = Math.Min(70, 14 + Invasoes * 5) * (horda ? 2 : 1);

        for (var i = 0; i < quantos; i++)
        {
            // metade sai de uma das cavernas, metade vem da mata em volta
            var p = i % 2 == 0
                ? bocas[_random.Next(bocas.Count)] + new Posicao(_random.Next(-3, 4), _random.Next(-2, 4))
                : NoAnel(vila.Chegada, 105, 135);
            if (!vila.Mapa.EhCaminhavel(p) || vila.Distancia(Alvo.Subir, p) == Andar.SemCaminho) continue;

            var especie = Invasoes >= 4 && i % 9 == 0 ? Especie.Troll : Invasoes >= 2 && i % 3 == 0 ? Especie.Orc : Especie.Goblin;
            var novo = Monstro.Criar(especie, p, ameaca, invasor: true);
            Encorpar(novo, 0);
            Monstros[0].Add(novo);
        }
        if (horda)
        {
            var gigante = Monstro.Criar(Especie.Gigante, bocas[_random.Next(bocas.Count)], ameaca * 1.5, invasor: true);
            Encorpar(gigante, 0);
            Monstros[0].Add(gigante);
        }
        // a partir da segunda invasão, um mago sombrio vem junto (dois na grande horda)
        if (Invasoes >= 2)
            for (var k = 0; k < (horda ? 2 : 1); k++)
            {
                var p = NoAnel(vila.Chegada, 105, 135);
                if (vila.Mapa.EhCaminhavel(p) && vila.Distancia(Alvo.Subir, p) != Andar.SemCaminho) Monstros[0].Add(CriarMago(p, true));
            }
        _mortesNaVespera = Mortes;
        AbalarComInvasao(horda);
        Anotar(horda
            ? $"!!! A GRANDE HORDA do inverno marcha contra a vila (ameaça ×{ameaca:0.0}) !!!"
            : $"!! INVASÃO {Invasoes}: monstros atacam a vila à noite !!",
            Monstros[0].LastOrDefault(m => m.Invasor) is { } frente ? Em(0, frente.Posicao) : null);
    }

    private Posicao NoAnel(Posicao centro, int minimo, int maximo)
    {
        var angulo = _random.NextDouble() * Math.Tau;
        var raio = _random.Next(minimo, maximo);
        return new Posicao(
            Math.Clamp(centro.X + (int)(raio * 1.2 * Math.Cos(angulo)), 2, LarguraDaVila - 3),
            Math.Clamp(centro.Y + (int)(raio * 0.8 * Math.Sin(angulo)), 2, AlturaDaVila - 3));
    }

    private void ContarBaixas()
    {
        if (_mortesNaVespera is not { } antes) return;
        _mortesNaVespera = null;
        var baixas = Mortes - antes;
        if (baixas > 0) Anotar($"A vila amanhece e conta {baixas} {(baixas == 1 ? "morto" : "mortos")}.");
        if (baixas >= 5) Animar("derrota na defesa", -8, 3);
    }

    private void Desabar()
    {
        var n = _random.Next(1, Andares.Count);
        var gente = Habitantes.Where(h => h.Andar == n).ToList();
        if (gente.Count == 0) return;

        var centro = gente[_random.Next(gente.Count)].Posicao;
        var andar = Andares[n];
        for (var x = centro.X - 5; x <= centro.X + 5; x++)
            for (var y = centro.Y - 5; y <= centro.Y + 5; y++)
                if (andar.Mapa[x, y] == TipoDeCelula.Chao && _random.Next(3) == 0)
                    andar.Mapa[x, y] = TipoDeCelula.Entulho;

        var feridos = gente.Where(h => Distancia(h.Posicao, centro) <= 7).ToList();
        foreach (var h in feridos)
        {
            h.Vida -= _random.Next(8, 22);
            h.Ferimento = "num desabamento";
        }
        Anotar($"!! Desabamento na caverna {andar.Nome}: {feridos.Count} atingidos.", Em(n, centro));
    }

    // --- expedições contra chefes --------------------------------------------------------------

    /// <summary>As expedições se revezam entre o dragão e os gigantes da mata, que renascem sem parar.</summary>
    private int? EscolherChefe()
    {
        if (Andares.FirstOrDefault(a => a.Masmorra == MasmorraDoGelo && a.TemChefe) is { } gelo && Ciclo / CiclosPorDia % 3 == 2) return gelo.Indice;
        if (Andares.FirstOrDefault(a => a.Masmorra == MasmorraDaLava && a.TemChefe) is { } lava && Ciclo / CiclosPorDia % 5 == 4) return lava.Indice;
        var dragao = Andares[_andarDoDragao].TemDragao;
        if (dragao && (Ciclo / CiclosPorDia % 2 == 0 || !Andares[0].TemChefe)) return _andarDoDragao;
        return Andares[0].TemChefe ? 0 : null;
    }

    /// <summary>Devolve se a expedição saiu. <paramref name="escolhido"/> é o andar do chefe que o jogador quer enfrentar.</summary>
    private bool ConvocarExpedicao(int? escolhido = null)
    {
        if (Habitantes.Any(h => h.Expedicao)) return false;
        if ((escolhido ?? EscolherChefe()) is not { } alvo || !Andares[alvo].TemChefe) return false;

        // quem manda a expedição aceita um grupo menor
        var minimo = escolhido is null ? 6 : 4;
        var elite = Habitantes
            .Where(h => h.Oficio == Oficio.Guerreira && !h.Crianca && h.Nivel >= (alvo == 0 ? 7 : 8) && !h.Voltando && h.Vida >= h.VidaMaxima * 0.8 && !FogeDaExpedicao(h))
            .OrderByDescending(h => h.Nivel)
            .Take(14)
            .ToList();
        // a capitã vai na frente, mesmo abaixo do nível pedido, se estiver inteira e descansada
        if (Capita is { Oficio: Oficio.Guerreira, Crianca: false, Voltando: false } capita && capita.Vida >= capita.VidaMaxima * 0.8 && !elite.Contains(capita))
        {
            if (elite.Count >= 14) elite.RemoveAt(elite.Count - 1);
            elite.Add(capita);
        }
        if (elite.Count < minimo) return false;

        foreach (var h in elite) { h.Expedicao = true; h.AndarDaExpedicao = alvo; }
        // as caçadas aos gigantes são rotina; só a marcha contra o dragão é notícia
        if (Andares[alvo].Masmorra == MasmorraDoGelo) Anotar($"** {elite.Count} guerreiras partem em expedição contra o Colosso de Gelo **", Em(alvo, Andares[alvo].Chegada));
        else if (Andares[alvo].Masmorra == MasmorraDaLava) Anotar($"** {elite.Count} guerreiras partem em expedição contra o Titã de Magma **", Em(alvo, Andares[alvo].Chegada));
        else if (alvo != 0) Anotar($"** {elite.Count} guerreiras partem em expedição contra o dragão **", OndeEstaODragao());
        return true;
    }

    private void Expedicionar(Habitante h, Andar andar)
    {
        var alvo = h.AndarDaExpedicao;
        if (h.Andar == alvo)
        {
            if (!andar.TemChefe) { h.Expedicao = false; return; }
            h.Acao = "atrás do chefe";
            if (!Caminhar(h, andar, Alvo.Chefe)) h.Expedicao = false;
            return;
        }

        if (Andares[alvo].Masmorra == MasmorraDoGelo) { MarcharParaOGelo(h, andar); return; }
        if (Andares[alvo].Masmorra == MasmorraDaLava) { MarcharParaALava(h, andar); return; }

        // fora do caminho (ou na vila, com o alvo lá embaixo): sobe ou desce até chegar
        if (alvo == 0 || !andar.NoCaminhoDoCovil) { h.Acao = "marchando pro chefe"; Subir(h, andar); return; }
        h.Acao = "marchando pro covil do dragão";
        if (andar.Covil.Contains(h.Posicao)) DescerPelaCorda(h, andar.Descidas[h.Posicao]);
        else if (!Caminhar(h, andar, Alvo.Covil)) h.Expedicao = false;
    }

    internal void AbaterChefe(Habitante h, Monstro m)
    {
        ChefesAbatidos++;
        Animar("vitória sobre um chefe", 12, 3);
        Consagrar(h, m.Especie);
        Ganhar(Fonte.Saque, m.Especie == Especie.Dragao ? 2000 : 1500);
        if (m.Especie == Especie.Dragao) PartilharOTesouroDoDragao();
        foreach (var outro in Habitantes) outro.Expedicao = false;
        if (m.Especie != Especie.Gigante) Anotar($"** {h.NomeCompleto} derruba {m.Nome}! O tesouro vai pra vila. **", Em(h));
    }
}
