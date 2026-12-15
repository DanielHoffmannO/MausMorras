using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Como o mapa responde à sociedade: construções, trilhas, lavouras, muralha, acampamentos.</summary>
public sealed partial class Mundo
{
    private int[] _pisadas = Array.Empty<int>();
    private readonly Queue<Posicao> _obraDaMuralha = new();
    private List<bool> _temAcampamento = new();

    private const int MaximoDeCasas = 260;

    public int Casas { get; private set; }
    public int Lavouras { get; private set; }
    public int Torres { get; private set; }
    public bool TemEnfermaria { get; private set; }
    public bool TemFerraria { get; private set; }
    public bool TemTaverna { get; private set; }
    public bool TemTemplo { get; private set; }
    public bool TemMuralha { get; private set; }
    public bool TemArena { get; private set; }
    public bool TemMercado { get; private set; }
    public List<Posicao> PosicoesDasTorres { get; } = new();

    /// <summary>Uma caravana de mercadores troca o que a vila tem de sobra pelo que falta.</summary>
    private void ReceberCaravana()
    {
        if (!TemMercado) return;
        if (Comida < 400 && Tesouro >= 150)
        {
            Tesouro -= 150;
            Comida += 400;
            Anotar("Uma caravana vende comida à vila.");
        }
        else if (Madeira > 1000)
        {
            Tesouro += (Madeira - 1000) / 2;
            Madeira = 1000;
        }
    }

    public string Era => TemCastelo ? "Reino" : TemMuralha && TemTemplo ? "Fortaleza" : TemTaverna && TemFerraria ? "Cidade" : Casas >= 15 ? "Vila" : "Acampamento";

    /// <summary>Efeito de pisar numa célula: armadilhas, cogumelos, altares, tesouros e trilhas.</summary>
    private void Pisar(Habitante h)
    {
        var mapa = Andares[h.Andar].Mapa;
        int x = h.Posicao.X, y = h.Posicao.Y;
        switch (mapa[x, y])
        {
            case TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Flor when h.Andar == 0:
                if (++_pisadas[y * LarguraDaVila + x] >= PisadasParaTrilha) mapa[x, y] = TipoDeCelula.Terra;
                break;
            case TipoDeCelula.Lava:
                QueimarNaLava(h);
                break;
            case TipoDeCelula.Armadilha:
                h.Vida -= _random.Next(6, 10 + h.Andar * 4);
                h.Ferimento = "numa armadilha";
                mapa[x, y] = TipoDeCelula.Chao;
                break;
            case TipoDeCelula.Cogumelo when h.Fome > 25 || h.Vida < h.VidaMaxima:
                h.Fome = Math.Max(0, h.Fome - 30);
                h.Vida = Math.Min(h.VidaMaxima, h.Vida + 8);
                mapa[x, y] = TipoDeCelula.Chao;
                break;
            case TipoDeCelula.Ouro or TipoDeCelula.Item:
                h.Carga += 3;
                mapa[x, y] = TipoDeCelula.Chao;
                break;
            case TipoDeCelula.Cristal:
                h.Carga += 6;
                mapa[x, y] = TipoDeCelula.Chao;
                break;
            case TipoDeCelula.Bau:
                if (_random.Next(2) == 0) h.Arma = Math.Min(8, h.Arma + 1);
                else h.Armadura = Math.Min(8, h.Armadura + 1);
                h.Carga += 4;
                mapa[x, y] = TipoDeCelula.Chao;
                if (h.Andar == 0 && _tesourosDeBioma.Contains(h.Posicao)) SaquearBauDeBioma(h);
                else if (h.Andar == 0) Anotar($"{h.NomeCompleto} acha um tesouro nas ruínas da mata.", Em(h));
                break;
            case TipoDeCelula.Altar when h.Vida < h.VidaMaxima:
                h.Vida = h.VidaMaxima;
                h.Experiencia += 3;
                break;
        }
    }

    private void DeixarMarca(Habitante h)
    {
        var mapa = Andares[h.Andar].Mapa;
        if (mapa[h.Posicao.X, h.Posicao.Y] is TipoDeCelula.Chao or TipoDeCelula.Grama or TipoDeCelula.Terra)
            mapa[h.Posicao.X, h.Posicao.Y] = h.Andar == 0 ? TipoDeCelula.Tumulo : TipoDeCelula.Ossos;
    }

    private void Evoluir()
    {
        if (Ciclo % 4 == 0) AtirarDasTorres();
        AvancarCorrupcao();
        if (Ciclo % 6 == 0) Rebrotar();
        if (Ciclo % 25 == 0) FaxinarCaverna(Andares[1 + (int)(Ciclo / 25 % (Andares.Count - 1))]);
        if (_obraDaMuralha.Count > 0 && Ciclo % 3 == 0 && Madeira >= 3) AssentarMuralha();
        if (Ciclo % 25 == 0) Planejar();
        if (Ciclo % 200 == 0) MontarAcampamentos();
    }

    private void Planejar()
    {
        // obra grande pendente segura a madeira: sem isso as casas comiam tudo e a cidade nunca saía
        if (!TemEnfermaria && Mortes >= 3) { if (Erguer(TipoDeCelula.Enfermaria, 100)) { TemEnfermaria = true; Anotar("++ A vila ergue uma enfermaria.", _ultimaObra); } }
        else if (!TemFerraria && Tesouro >= 400) { if (Erguer(TipoDeCelula.Ferraria, 150)) { TemFerraria = true; Anotar("++ A ferraria acende a forja.", _ultimaObra); } }
        else if (!TemTaverna && Casas >= 20) { if (Erguer(TipoDeCelula.Taverna, 150)) { TemTaverna = true; Anotar("++ Abre a primeira taverna.", _ultimaObra); } }
        else if (!TemMuralha && Invasoes >= 2) ProjetarMuralha();
        else if (!TemArena && Casas >= 30 && Tesouro >= 100) { if (Erguer(TipoDeCelula.Arena, 150)) { TemArena = true; Anotar("++ A arena de treino abre as portas.", _ultimaObra); } }
        else if (!TemMercado && Casas >= 25 && Tesouro >= 100) { if (Erguer(TipoDeCelula.Mercado, 120)) { TemMercado = true; Anotar("++ O mercado abre; caravanas virão comerciar.", _ultimaObra); } }
        else if (!TemTemplo && Casas >= 45) { if (Erguer(TipoDeCelula.Templo, 250)) { TemTemplo = true; Anotar("++ O templo fica pronto.", _ultimaObra); } }
        else if (!TemBiblioteca && Casas >= 60 && Tesouro >= PrecoDaBiblioteca) ErguerCaro(TipoDeCelula.Biblioteca);
        else if (TemBiblioteca && !TemEstatua && TemHeroi && Tesouro >= PrecoDaEstatua) ErguerCaro(TipoDeCelula.Estatua);
        else if (TemBiblioteca && !TemCastelo && TemFortaleza && Casas >= 100 && Tesouro >= PrecoDoCastelo) ErguerCaro(TipoDeCelula.Castelo);
        else if (_obraDaMuralha.Count > 0 && Madeira < 120) return;
        else if (Torres < Math.Min(12, Invasoes) && Ciclo % 100 == 0) { if (Erguer(TipoDeCelula.Torre, 80)) Anotar($"++ Torre de vigia {Torres} de pé.", _ultimaObra); }
        else if (Lavouras < 4 + Habitantes.Count / 15 && Lavouras < 24 && Ciclo % 50 == 0) { if (Semear() && Lavouras % 5 == 1) Anotar($"++ Lavouras plantadas: {Lavouras}.", _ultimaObra); }
        else if (Casas < MaximoDeCasas) Construir();
    }

    /// <summary>Procura um terreno livre perto da vila.</summary>
    private Posicao? Terreno(int largura, int altura, int minimo, int maximo)
    {
        var vila = Andares[0];
        for (var t = 0; t < 250; t++)
        {
            int x = vila.Chegada.X + _random.Next(-maximo, maximo + 1), y = vila.Chegada.Y + _random.Next(-maximo * 2 / 3, maximo * 2 / 3 + 1);
            var centro = new Posicao(x + largura / 2, y + altura / 2);
            if (Distancia(centro, vila.Chegada) < minimo) continue;
            if (LoteLivre(x, y, largura, altura)) return new Posicao(x, y);
        }
        return null;
    }

    /// <summary>
    /// O lote precisa estar livre, com uma célula de folga em volta pra nunca fechar uma passagem.
    /// As árvores do lote são derrubadas.
    /// </summary>
    private bool LoteLivre(int x, int y, int largura, int altura)
    {
        var vila = Andares[0];
        var centro = new Posicao(x + largura / 2, y + altura / 2);
        if (vila.Descidas.Keys.Any(e => Distancia(centro, e) < 8)) return false;
        for (var i = -1; i <= largura; i++)
            for (var j = -1; j <= altura; j++)
                if (vila.Mapa[x + i, y + j] is not (TipoDeCelula.Grama or TipoDeCelula.Chao or TipoDeCelula.Terra or TipoDeCelula.Arvore or TipoDeCelula.Flor) && !ChaoDeBioma(vila.Mapa[x + i, y + j])
                    || Habitantes.Any(h => h.Andar == 0 && h.Posicao.X == x + i && h.Posicao.Y == y + j))
                    return false;

        for (var i = -1; i <= largura; i++)
            for (var j = -1; j <= altura; j++)
            {
                if (vila.Mapa[x + i, y + j] == TipoDeCelula.Arvore) vila.Mapa[x + i, y + j] = TipoDeCelula.Grama;
                else if (ChaoDeBioma(vila.Mapa[x + i, y + j])) vila.Mapa[x + i, y + j] = ChaoLimpoDoBioma(vila.Mapa[x + i, y + j]);
            }
        return true;
    }

    private void Preencher(Posicao p, int largura, int altura, Func<int, int, TipoDeCelula> celula)
    {
        for (var i = 0; i < largura; i++)
            for (var j = 0; j < altura; j++)
                Andares[0].Mapa[p.X + i, p.Y + j] = celula(i, j);
        Andares[0].Reconstruir();
        _ultimaObra = Em(0, p);
    }

    private void Edificar(TipoDeCelula tipo, Posicao p)
    {
        if (tipo == TipoDeCelula.Torre)
        {
            Preencher(p, 1, 1, (_, _) => tipo);
            Torres++;
            PosicoesDasTorres.Add(p);
            return;
        }
        if (tipo is TipoDeCelula.Estatua or TipoDeCelula.Castelo) { EdificarObraCara(tipo, p); return; }
        // as bordas são casas; o símbolo do prédio fica no meio
        Preencher(p, 5, 3, (i, j) => i is >= 1 and <= 3 && j == 1 ? tipo : TipoDeCelula.Casa);
    }

    private void PlantarLavoura(Posicao p)
    {
        Preencher(p, 6, 2, (_, _) => TipoDeCelula.Plantacao);
        Lavouras++;
    }

    private void ConstruirCasa(Posicao p)
    {
        Preencher(p, 2, 2, (_, _) => TipoDeCelula.Casa);
        Casas++;
        if (Casas % 10 == 0) Anotar($"++ A vila chega a {Casas} casas.", _ultimaObra);
    }

    private bool Erguer(TipoDeCelula tipo, int custo)
    {
        if (Madeira < custo) return false;
        var torre = tipo == TipoDeCelula.Torre;
        if (Terreno(torre ? 1 : 5, torre ? 1 : 3, torre ? 20 : 12, torre ? 44 : 36) is not { } p) return false;
        Edificar(tipo, p);
        Madeira -= custo;
        return true;
    }

    private bool Semear()
    {
        if (Madeira < 20 || Terreno(6, 2, 16, 55) is not { } p) return false;
        PlantarLavoura(p);
        Madeira -= 20;
        return true;
    }

    private void Construir()
    {
        if (Madeira < 30 || Terreno(2, 2, 13, 40) is not { } p) return;
        ConstruirCasa(p);
        Madeira -= 30;
    }

    private void ProjetarMuralha()
    {
        TemMuralha = true;
        var c = Andares[0].Chegada;
        const int meiaLargura = 52, meiaAltura = 36;
        // vãos largos no meio de cada lado: são os portões, e garantem que nada fica isolado
        for (var d = -meiaLargura; d <= meiaLargura; d++)
            if (Math.Abs(d) > 4 && Math.Abs(Math.Abs(d) - 28) > 2)
            {
                _obraDaMuralha.Enqueue(new Posicao(c.X + d, c.Y - meiaAltura));
                _obraDaMuralha.Enqueue(new Posicao(c.X + d, c.Y + meiaAltura));
            }
        for (var d = -meiaAltura + 1; d < meiaAltura; d++)
            if (Math.Abs(d) > 4 && Math.Abs(Math.Abs(d) - 19) > 2)
            {
                _obraDaMuralha.Enqueue(new Posicao(c.X - meiaLargura, c.Y + d));
                _obraDaMuralha.Enqueue(new Posicao(c.X + meiaLargura, c.Y + d));
            }
        Anotar("++ Começa a obra da muralha.", Em(0, _obraDaMuralha.Peek()));
    }

    private void AssentarMuralha()
    {
        var p = _obraDaMuralha.Dequeue();
        var mapa = Andares[0].Mapa;
        if (mapa[p.X, p.Y] is TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Chao or TipoDeCelula.Arvore or TipoDeCelula.Flor
            && !Habitantes.Any(h => h.Andar == 0 && h.Posicao == p) && !Monstros[0].Any(m => m.Posicao == p))
        {
            mapa[p.X, p.Y] = TipoDeCelula.Muralha;
            Madeira -= 3;
            if (_obraDaMuralha.Count % 10 == 0) Andares[0].Reconstruir();
        }
        if (_obraDaMuralha.Count == 0) { Andares[0].Reconstruir(); Anotar("++ A muralha está completa.", Em(0, p)); }
    }

    private void AtirarDasTorres()
    {
        foreach (var torre in PosicoesDasTorres)
        {
            var alvo = Monstros[0].FirstOrDefault(m => m.Especie != Especie.Unicornio && Distancia(m.Posicao, torre) <= AlcanceDasTorres);
            if (alvo is null) continue;
            alvo.Vida -= Reforcadas.Contains(torre) ? 10 : 5;
            if (alvo.Vida <= 0)
            {
                Monstros[0].Remove(alvo); Abates++; DeixarCorpo(0, alvo);
                if (alvo.Especie == Especie.Mago) DerrubarMago(alvo, "Uma torre", Em(0, torre));
            }
        }
    }

    private void Rebrotar()
    {
        // mata volta a crescer longe do centro; cogumelos e cristais reaparecem nas cavernas
        var vila = Andares[0];
        var p = new Posicao(_random.Next(2, LarguraDaVila - 2), _random.Next(2, AlturaDaVila - 2));
        if (vila.Mapa[p.X, p.Y] == TipoDeCelula.Grama && Distancia(p, vila.Chegada) > 45)
        {
            var folga = true;
            for (var i = -1; i <= 1; i++)
                for (var j = -1; j <= 1; j++)
                    folga &= vila.Mapa.EhCaminhavel(p.X + i, p.Y + j);
            if (folga) vila.Mapa[p.X, p.Y] = _random.Next(3) == 0 ? TipoDeCelula.ArvoreFrutifera : TipoDeCelula.Arvore;
        }

        var n = _random.Next(1, Andares.Count);
        if (SortearChao(Andares[n].Mapa, Andares[n].Chegada, 12) is { } c)
            Andares[n].Mapa[c.X, c.Y] = _random.Next(10) switch
            {
                0 => TipoDeCelula.Armadilha, 1 or 2 => TipoDeCelula.Cristal, 3 => TipoDeCelula.Bau, _ => TipoDeCelula.Cogumelo
            };
    }

    private void MontarAcampamentos()
    {
        for (var n = 1; n < Andares.Count; n++)
        {
            var andar = Andares[n];
            if (_temAcampamento[n] || andar.TotalExplorado < andar.TotalCaminhavel / 2) continue;
            var gente = Habitantes.Where(h => h.Andar == n && Distancia(h.Posicao, andar.Chegada) > 40).ToList();
            if (gente.Count == 0) continue;
            var c = gente[_random.Next(gente.Count)].Posicao;
            andar.Mapa[c.X, c.Y] = TipoDeCelula.Acampamento;
            foreach (var (dx, dy) in new[] { (-2, -1), (2, -1), (-2, 1), (2, 1) })
                if (andar.Mapa.EhCaminhavel(c.X + dx, c.Y + dy)) andar.Mapa[c.X + dx, c.Y + dy] = TipoDeCelula.Tocha;
            _temAcampamento[n] = true;
            andar.Reconstruir();
            Anotar($"++ Acampamento montado na caverna {andar.Nome}.", Em(n, c));
        }
    }
}
