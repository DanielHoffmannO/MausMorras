using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

/// <summary>Como o mapa responde à sociedade: construções, trilhas, lavouras, muralha, acampamentos.</summary>
public sealed partial class Mundo
{
    private readonly int[] _pisadas = new int[Largura * Altura];
    private readonly Queue<Posicao> _obraDaMuralha = new();
    private readonly bool[] _temAcampamento = new bool[Profundidade];

    public int Lavouras { get; private set; }
    public int Torres { get; private set; }
    public bool TemEnfermaria { get; private set; }
    public bool TemFerraria { get; private set; }
    public bool TemTaverna { get; private set; }
    public bool TemTemplo { get; private set; }
    public bool TemMuralha { get; private set; }
    public List<Posicao> PosicoesDasTorres { get; } = new();

    public int LimiteDePopulacao => Math.Min(230, Populacao + Math.Max(0, Casas - 60));

    public string Era => TemMuralha && TemTemplo ? "Fortaleza" : TemTaverna && TemFerraria ? "Cidade" : Casas >= 15 ? "Vila" : "Acampamento";

    private void Povoar(MapaDaMasmorra mapa, int andar, Posicao chegada)
    {
        void Espalhar(TipoDeCelula tipo, int grupos, int porGrupo)
        {
            for (var g = 0; g < grupos; g++)
            {
                if (SortearChao(mapa, chegada, 12) is not { } c) continue;
                mapa[c.X, c.Y] = tipo;
                for (var i = 1; i < porGrupo; i++)
                {
                    int x = c.X + _random.Next(-2, 3), y = c.Y + _random.Next(-2, 3);
                    if (mapa[x, y] == TipoDeCelula.Chao) mapa[x, y] = tipo;
                }
            }
        }

        Espalhar(TipoDeCelula.Cogumelo, 30, 5);
        Espalhar(TipoDeCelula.Cristal, 6 + andar * 5, 3);
        Espalhar(TipoDeCelula.Armadilha, 12 + andar * 9, 2);
        Espalhar(TipoDeCelula.Bau, 8 + andar * 2, 1);
        Espalhar(TipoDeCelula.Ossos, 14, 3);
        Espalhar(TipoDeCelula.Tocha, 25, 1);
        Espalhar(TipoDeCelula.Altar, 2, 1);
    }

    private Posicao? SortearChao(MapaDaMasmorra mapa, Posicao longeDe, int minimo)
    {
        for (var t = 0; t < 200; t++)
        {
            var p = new Posicao(_random.Next(Largura), _random.Next(Altura));
            if (mapa[p.X, p.Y] == TipoDeCelula.Chao && Distancia(p, longeDe) >= minimo) return p;
        }
        return null;
    }

    /// <summary>Efeito de pisar numa célula: armadilhas, cogumelos, altares, tesouros e trilhas.</summary>
    private void Pisar(Habitante h)
    {
        var mapa = Andares[h.Andar].Mapa;
        int x = h.Posicao.X, y = h.Posicao.Y;
        switch (mapa[x, y])
        {
            case TipoDeCelula.Grama when h.Andar == 0:
                if (++_pisadas[y * Largura + x] >= 45) mapa[x, y] = TipoDeCelula.Terra;
                break;
            case TipoDeCelula.Armadilha:
                h.Vida -= _random.Next(6, 10 + h.Andar * 4);
                mapa[x, y] = TipoDeCelula.Chao;
                if (h.Vida <= 0) Anotar($"{h.Nome} caiu numa armadilha.");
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
        if (Ciclo % 6 == 0) Rebrotar();
        if (_obraDaMuralha.Count > 0 && Ciclo % 3 == 0 && Madeira >= 3) AssentarMuralha();
        if (Ciclo % 25 == 0) Planejar();
        if (Ciclo % 200 == 0) MontarAcampamentos();
    }

    private void Planejar()
    {
        // obra grande pendente segura a madeira: sem isso as casas comiam tudo e a cidade nunca saía
        if (!TemEnfermaria && Mortes >= 3) { if (Erguer(TipoDeCelula.Enfermaria, 100)) { TemEnfermaria = true; Anotar("++ A vila ergue uma enfermaria."); } }
        else if (!TemFerraria && Tesouro >= 400) { if (Erguer(TipoDeCelula.Ferraria, 150)) { TemFerraria = true; Anotar("++ A ferraria acende a forja."); } }
        else if (!TemTaverna && Casas >= 20) { if (Erguer(TipoDeCelula.Taverna, 150)) { TemTaverna = true; Anotar("++ Abre a primeira taverna."); } }
        else if (!TemMuralha && Invasoes >= 2) ProjetarMuralha();
        else if (!TemTemplo && Casas >= 45) { if (Erguer(TipoDeCelula.Templo, 250)) { TemTemplo = true; Anotar("++ O templo fica pronto."); } }
        else if (_obraDaMuralha.Count > 0 && Madeira < 120) return;
        else if (Torres < Math.Min(12, Invasoes) && Ciclo % 100 == 0) { if (Erguer(TipoDeCelula.Torre, 80)) Anotar($"++ Torre de vigia {Torres} de pé."); }
        else if (Lavouras < 4 + Habitantes.Count / 15 && Lavouras < 24 && Ciclo % 50 == 0) { if (Semear() && Lavouras % 5 == 1) Anotar($"++ Lavouras plantadas: {Lavouras}."); }
        else if (Casas < 180) Construir();
    }

    /// <summary>Acha um terreno livre, com uma célula de folga em volta pra nunca fechar passagem.</summary>
    private Posicao? Terreno(int largura, int altura, int minimo, int maximo)
    {
        var vila = Andares[0];
        for (var t = 0; t < 250; t++)
        {
            int x = vila.Chegada.X + _random.Next(-maximo, maximo + 1), y = vila.Chegada.Y + _random.Next(-maximo * 2 / 3, maximo * 2 / 3 + 1);
            var centro = new Posicao(x + largura / 2, y + altura / 2);
            if (Distancia(centro, vila.Chegada) < minimo || Distancia(centro, vila.Escada!.Value) < 8) continue;
            var livre = true;
            for (var i = -1; i <= largura && livre; i++)
                for (var j = -1; j <= altura && livre; j++)
                    livre = vila.Mapa[x + i, y + j] is TipoDeCelula.Grama or TipoDeCelula.Chao or TipoDeCelula.Terra or TipoDeCelula.Arvore
                        && !Habitantes.Any(h => h.Andar == 0 && h.Posicao.X == x + i && h.Posicao.Y == y + j);
            if (!livre) continue;
            // limpa as árvores do lote e da folga
            for (var i = -1; i <= largura; i++)
                for (var j = -1; j <= altura; j++)
                    if (vila.Mapa[x + i, y + j] == TipoDeCelula.Arvore) vila.Mapa[x + i, y + j] = TipoDeCelula.Grama;
            return new Posicao(x, y);
        }
        return null;
    }

    private bool Erguer(TipoDeCelula tipo, int custo)
    {
        if (Madeira < custo) return false;
        var torre = tipo == TipoDeCelula.Torre;
        int largura = torre ? 1 : 5, altura = torre ? 1 : 3;
        if (Terreno(largura, altura, torre ? 20 : 12, torre ? 44 : 36) is not { } p) return false;
        var mapa = Andares[0].Mapa;
        for (var i = 0; i < largura; i++)
            for (var j = 0; j < altura; j++)
                mapa[p.X + i, p.Y + j] = torre || (i is >= 1 and <= 3 && j == 1) ? tipo : TipoDeCelula.Casa;
        if (torre) { Torres++; PosicoesDasTorres.Add(p); }
        Madeira -= custo;
        Andares[0].Reconstruir();
        return true;
    }

    private bool Semear()
    {
        if (Madeira < 20 || Terreno(6, 2, 16, 55) is not { } p) return false;
        for (var i = 0; i < 6; i++)
            for (var j = 0; j < 2; j++)
                Andares[0].Mapa[p.X + i, p.Y + j] = TipoDeCelula.Plantacao;
        Lavouras++;
        Madeira -= 20;
        Andares[0].Reconstruir();
        return true;
    }

    private void Construir()
    {
        if (Madeira < 30 || Terreno(2, 2, 13, 40) is not { } p) return;
        for (var i = 0; i < 2; i++)
            for (var j = 0; j < 2; j++)
                Andares[0].Mapa[p.X + i, p.Y + j] = TipoDeCelula.Casa;
        Madeira -= 30;
        Casas++;
        Andares[0].Reconstruir();
        if (Casas % 10 == 0) Anotar($"++ A vila chega a {Casas} casas.");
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
        Anotar("++ Começa a obra da muralha.");
    }

    private void AssentarMuralha()
    {
        var p = _obraDaMuralha.Dequeue();
        var mapa = Andares[0].Mapa;
        if (mapa[p.X, p.Y] is TipoDeCelula.Grama or TipoDeCelula.Terra or TipoDeCelula.Chao or TipoDeCelula.Arvore
            && !Habitantes.Any(h => h.Andar == 0 && h.Posicao == p) && !Monstros[0].Any(m => m.Posicao == p))
        {
            mapa[p.X, p.Y] = TipoDeCelula.Muralha;
            Madeira -= 3;
            if (_obraDaMuralha.Count % 10 == 0) Andares[0].Reconstruir();
        }
        if (_obraDaMuralha.Count == 0) { Andares[0].Reconstruir(); Anotar("++ A muralha está completa."); }
    }

    private void AtirarDasTorres()
    {
        foreach (var torre in PosicoesDasTorres)
        {
            var alvo = Monstros[0].FirstOrDefault(m => Distancia(m.Posicao, torre) <= 16);
            if (alvo is null) continue;
            alvo.Vida -= 5;
            if (alvo.Vida <= 0) { Monstros[0].Remove(alvo); Abates++; }
        }
    }

    private void Rebrotar()
    {
        // mata volta a crescer longe do centro; cogumelos e cristais reaparecem nas cavernas
        var vila = Andares[0];
        var p = new Posicao(_random.Next(2, Largura - 2), _random.Next(2, Altura - 2));
        if (vila.Mapa[p.X, p.Y] == TipoDeCelula.Grama && Distancia(p, vila.Chegada) > 45)
        {
            var folga = true;
            for (var i = -1; i <= 1; i++)
                for (var j = -1; j <= 1; j++)
                    folga &= vila.Mapa.EhCaminhavel(p.X + i, p.Y + j);
            if (folga) vila.Mapa[p.X, p.Y] = _random.Next(3) == 0 ? TipoDeCelula.ArvoreFrutifera : TipoDeCelula.Arvore;
        }

        var n = _random.Next(1, Profundidade);
        if (SortearChao(Andares[n].Mapa, Andares[n].Chegada, 12) is { } c)
            Andares[n].Mapa[c.X, c.Y] = _random.Next(10) switch
            {
                0 => TipoDeCelula.Armadilha, 1 or 2 => TipoDeCelula.Cristal, 3 => TipoDeCelula.Bau, _ => TipoDeCelula.Cogumelo
            };
    }

    private void MontarAcampamentos()
    {
        for (var n = 1; n < Profundidade; n++)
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
            Anotar($"++ Acampamento montado na caverna {n}.");
        }
    }
}
