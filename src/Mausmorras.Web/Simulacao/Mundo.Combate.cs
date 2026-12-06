using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Web.Simulacao;

/// <summary>Lutas, monstros, invasões, desabamentos e a expedição ao dragão.</summary>
public sealed partial class Mundo
{
    public int Invasoes { get; private set; }
    public int DragoesAbatidos { get; private set; }

    private void Lutar(Habitante h, Monstro m)
    {
        h.Acao = $"lutando contra {m.Nome}";
        m.Vida -= _random.Next(2, 6) + h.Nivel + h.Arma * 2 + (h.Oficio == Oficio.Guerreira ? 5 : 0);
        if (m.Vida > 0) return;

        Monstros[h.Andar].Remove(m);
        Abates++;
        h.Carga += m.Especie == Especie.Dragao ? 100 : 1;
        if (m.Especie == Especie.Dragao) AbaterDragao(h);
        GanharExperiencia(h, (int)m.Especie + 1);
    }

    private void GanharExperiencia(Habitante h, int pontos)
    {
        h.Experiencia += pontos;
        if (h.Experiencia < h.Nivel * 4) return;
        h.Experiencia = 0;
        h.Nivel++;
        h.Vida = h.VidaMaxima;
        if (h.Nivel % 4 == 0) Anotar($"{h.NomeCompleto} chega ao nível {h.Nivel}.");
    }

    private void MoverMonstros(int n)
    {
        if (Monstros[n].Count == 0) return;
        var andar = Andares[n];
        var presas = Habitantes.Where(h => h.Andar == n && h.Vida > 0).ToList();

        foreach (var m in Monstros[n])
        {
            var presa = presas.MinBy(h => Distancia(h.Posicao, m.Posicao));
            var distancia = presa is null ? int.MaxValue : Distancia(presa.Posicao, m.Posicao);

            if (distancia <= 1)
            {
                if (_random.Next(2) == 0) presa!.Vida -= DanoNoHabitante(m, presa);
                continue;
            }
            if (_random.Next(3) == 0) continue;

            Posicao destino;
            if (distancia <= m.Faro)
            {
                int dx = Math.Sign(presa!.Posicao.X - m.Posicao.X), dy = Math.Sign(presa.Posicao.Y - m.Posicao.Y);
                destino = m.Posicao + (dx != 0 && (dy == 0 || _random.Next(2) == 0) ? new Posicao(dx, 0) : new Posicao(0, dy));
            }
            else if (m.Invasor) destino = andar.Passo(Alvo.Subir, m.Posicao, _random) ?? m.Posicao + Sortear();
            else destino = m.Posicao + Sortear();

            if (andar.Mapa.EhCaminhavel(destino) && (n == 0 || destino != andar.Chegada)) m.Posicao = destino;
        }
    }

    private int DanoNoHabitante(Monstro m, Habitante h) =>
        Math.Max(1, _random.Next(m.Forca / 2, m.Forca + 1) - (h.Oficio == Oficio.Guerreira ? 3 : 0) - h.Armadura);

    // --- eventos ------------------------------------------------------------------------------

    private void Invadir()
    {
        Invasoes++;
        var vila = Andares[0];
        var boca = vila.Escada!.Value;
        var quantos = Math.Min(70, 14 + Invasoes * 5);

        for (var i = 0; i < quantos; i++)
        {
            // metade sai da caverna, metade vem das bordas do mapa
            var p = i % 2 == 0
                ? new Posicao(boca.X + _random.Next(-4, 5), boca.Y + _random.Next(-2, 5))
                : _random.Next(2) == 0
                    ? new Posicao(_random.Next(2) == 0 ? 2 : Largura - 3, _random.Next(2, Altura - 2))
                    : new Posicao(_random.Next(2, Largura - 2), _random.Next(2) == 0 ? 2 : Altura - 3);
            if (!vila.Mapa.EhCaminhavel(p) || vila.Distancia(Alvo.Subir, p) == Andar.SemCaminho) continue;

            var especie = Invasoes >= 4 && i % 9 == 0 ? Especie.Troll : Invasoes >= 2 && i % 3 == 0 ? Especie.Orc : Especie.Goblin;
            Monstros[0].Add(Monstro.Criar(especie, p, invasor: true));
        }
        Anotar($"!! INVASÃO {Invasoes}: monstros atacam a vila à noite !!");
    }

    private void Desabar()
    {
        var n = _random.Next(1, Profundidade);
        var gente = Habitantes.Where(h => h.Andar == n).ToList();
        if (gente.Count == 0) return;

        var centro = gente[_random.Next(gente.Count)].Posicao;
        var andar = Andares[n];
        for (var x = centro.X - 5; x <= centro.X + 5; x++)
            for (var y = centro.Y - 5; y <= centro.Y + 5; y++)
                if (andar.Mapa[x, y] == TipoDeCelula.Chao && _random.Next(3) == 0)
                    andar.Mapa[x, y] = TipoDeCelula.Entulho;

        var feridos = gente.Where(h => Distancia(h.Posicao, centro) <= 7).ToList();
        foreach (var h in feridos) h.Vida -= _random.Next(8, 22);
        Anotar($"!! Desabamento na caverna {n}: {feridos.Count} atingidos.");
    }

    // --- expedição ao dragão ------------------------------------------------------------------

    private void ConvocarExpedicao()
    {
        if (!Andares[^1].TemDragao || Habitantes.Any(h => h.Expedicao)) return;

        var elite = Habitantes
            .Where(h => h.Oficio == Oficio.Guerreira && !h.Crianca && h.Nivel >= 8 && !h.Voltando && h.Vida >= h.VidaMaxima * 0.8)
            .OrderByDescending(h => h.Nivel)
            .Take(14)
            .ToList();
        if (elite.Count < 6) return;

        foreach (var h in elite) h.Expedicao = true;
        Anotar($"** {elite.Count} guerreiras partem em expedição contra o dragão **");
    }

    private void Expedicionar(Habitante h, Andar andar)
    {
        if (h.Andar < Profundidade - 1) { Descer(h, andar, "marchando pro covil do dragão"); return; }
        if (!andar.TemDragao) { h.Expedicao = false; return; }

        h.Acao = "atrás do dragão";
        if (!Caminhar(h, andar, Alvo.Dragao)) h.Expedicao = false;
    }

    private void AbaterDragao(Habitante h)
    {
        DragoesAbatidos++;
        Tesouro += 5000;
        foreach (var outro in Habitantes) outro.Expedicao = false;
        Anotar($"** {h.NomeCompleto} derruba o DRAGÃO! O tesouro dele vai pra vila. **");
    }
}
