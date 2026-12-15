using System.Text.Json;

namespace Mausmorras.Aplicativo;

/// <summary>Desenho da tela (cabeçalho, mapa, crônica, painéis) a partir do quadro.</summary>
sealed partial class Interface
{
    private static readonly Dictionary<string, string> Estacoes = new() { ["Primavera"] = "primavera", ["Verao"] = "verão", ["Outono"] = "outono", ["Inverno"] = "inverno" };
    private static readonly string[] Climas = ["", "chuva", "neve", "tempestade"];
    private const int Branco = 0xffffff, Cinza = 0x8a8a92, Dourado = 0xe6c84a, Vermelho = 0xff6b6b, Azul = 0x2a4a7a;

    public void Desenhar(Tela t)
    {
        t.Limpar();
        var e = _fonte.Atual;
        if (e is null)
        {
            t.Texto(2, 1, "Mausmorras · conectando ao mundo...", Dourado);
            return;
        }
        var q = e.Quadro;
        // o cursor começa na chegada do andar e volta para ela ao trocar de andar
        if (_andarDoCursor != e.Andar || _cx < 0)
        {
            var chegada = q.Campo("chegada");
            (_cx, _cy, _andarDoCursor) = (chegada?.Item(0) ?? e.Largura / 2, chegada?.Item(1) ?? e.Altura / 2, e.Andar);
            _camX = _cx - t.Largura / 2; _camY = _cy - t.Altura / 2;
        }
        Cabecalho(t, e);
        Mapa(t, e);
        Rodape(t, e);
        if (_janela is { } j) DesenharJanela(t, j);
    }

    private void Cabecalho(Tela t, Estado e)
    {
        var q = e.Quadro;
        var noite = q.Bool("noite");
        var clima = q.Int("clima") is > 0 and < 4 ? " · " + Climas[q.Int("clima")] : "";
        var nome = e.Andar == 0 ? "Vila" : "Caverna " + q.Lista("andares").ElementAtOrDefault(e.Andar).Texto("nome");
        var animo = q.Extra("moral") is { } m ? $" · ânimo {m.Int("vila")}" : "";
        var vel = q.Int("velocidade");
        var linha = $"{nome} · dia {q.Int("dia")} {Estacoes.GetValueOrDefault(q.Texto("estacao"), q.Texto("estacao"))} {(noite ? "☾" : "☼")}{clima} · gente {q.Int("vivos")} · comida {q.Int("comida")} · madeira {q.Int("madeira")} · tesouro {q.Int("tesouro")}{animo} · {(vel == 0 ? "PAUSA" : vel + "×")}";
        t.Texto(0, 0, linha, Branco, 0x23242b, t.Largura);
        for (var x = linha.Length; x < t.Largura; x++) t.Fundo(x, 0, 0x23242b);

        // linha dos alertas (decisão pendente primeiro)
        var alertas = new List<(string, int)>();
        if (q.Campo("decisao") is { } d) alertas.Add(($"★ DECISÃO: {d.Texto("titulo")} (tecle D)", Dourado));
        var invasores = q.Int("invasores");
        if (invasores > 0) alertas.Add(($"‼ {invasores} invasores" + (e.Andar != 0 ? " na vila" : ""), Vermelho));
        if (q.Campo("evento") is { } ev) alertas.Add(($"☄ {ev.Texto("nome")} (faltam {(int)Math.Ceiling(ev.Int("restam") / 25.0)} h)", Dourado));
        var comida = q.Int("comida"); var vivos = q.Int("vivos");
        if (comida < Math.Max(30, vivos * 3)) alertas.Add((comida <= 0 ? "⚠ sem comida" : $"⚠ comida baixa ({comida})", Vermelho));
        var feridos = e.Gente.Count(g => !g.Crianca && g.VidaMaxima > 1 && g.Vida < g.VidaMaxima * 0.3);
        if (feridos > 0) alertas.Add(($"{feridos} quase morrendo", Cinza));
        if (q.Int("expedicaoTotal") > 0) alertas.Add(($"⚔ expedição {q.Int("expedicaoTotal")}", Dourado));
        if (q.Texto("festa") is { Length: > 0 } festa) alertas.Add(("♪ " + festa, 0x9fd6a0));
        if (q.Campo("guerra") is not null) alertas.Add(("⚔ guerra entre cidades", Vermelho));
        var x0 = 0;
        foreach (var (texto, cor) in alertas) x0 = t.Texto(x0, 1, texto + "  ", cor, Padrao(), t.Largura - x0);
        if (alertas.Count == 0) t.Texto(0, 1, "tudo calmo", Cinza);
    }

    private static int Padrao() => Tela.Padrao;

    private void Mapa(Tela t, Estado e)
    {
        const int topo = 2;
        var rodape = 9;
        var altura = Math.Max(3, t.Altura - topo - rodape);
        var largura = t.Largura;
        _mapaL = largura; _mapaA = altura;
        // a vista segue o cursor com uma folga de 4 casas
        var folga = 4;
        _camX = Math.Clamp(_camX, _cx - largura + 1 + folga, _cx - folga);
        _camY = Math.Clamp(_camY, _cy - altura + 1 + folga, _cy - folga);
        _camX = Math.Clamp(_camX, 0, Math.Max(0, e.Largura - largura));
        _camY = Math.Clamp(_camY, 0, Math.Max(0, e.Altura - altura));

        var q = e.Quadro;
        for (var sy = 0; sy < altura; sy++)
            for (var sx = 0; sx < largura; sx++)
            {
                var x = _camX + sx; var y = _camY + sy;
                if (x >= e.Largura || y >= e.Altura) continue;
                var v = e.Celula(x, y);
                if (v == 255 || !_dados.Celulas.TryGetValue(v, out var s)) continue;
                t.Por(sx, topo + sy, s.Letra, s.Cor, e.Andar == 0 && s.Fundo >= 0 ? s.Fundo : Tela.Padrao);
            }

        void Ponto(int x, int y, char letra, int cor, int fundo = Tela.Padrao)
        {
            var sx = x - _camX; var sy = y - _camY;
            if (sx < 0 || sy < 0 || sx >= largura || sy >= altura) return;
            t.Por(sx, topo + sy, letra, cor, fundo == Tela.Padrao ? t[sx, topo + sy].Fundo : fundo);
        }

        foreach (var c in q.Lista("cidades"))
            t.Texto(c.Int("x") - _camX, topo + c.Int("y") - _camY, c.Texto("nome"), Dourado);
        foreach (var c in q.Lista("caravanas")) Ponto(c.Item(0), c.Item(1), '$', Dourado);
        foreach (var p in q.Lista("presas"))
            if (p.Item(2) < _dados.Presas.Count) { var pr = _dados.Presas[p.Item(2)]; Ponto(p.Item(0), p.Item(1), pr.Letra, pr.Cor); }
        foreach (var m in q.Lista("monstros"))
        {
            var esp = m.Item(2);
            var s = _dados.Monstros.TryGetValue(esp, out var ms) ? ms : _dados.Monstros.GetValueOrDefault(esp >= 100 ? 5 : esp, new Dados.Simbolo('M', 0xff4d4d, "monstro"));
            var l = Math.Max(1, m.Item(3, 1));
            for (var j = 0; j < l; j++) for (var i = 0; i < l; i++) Ponto(m.Item(0) + i, m.Item(1) + j, s.Letra, s.Cor);
        }
        foreach (var p in e.Gente)
        {
            if (p.Andar != e.Andar) continue;
            var cor = p.Oficio < _dados.Oficios.Count ? _dados.Oficios[p.Oficio].Cor : Branco;
            var fundo = p.Id == _seguido ? 0x6a6a30 : _grupo.Contains(p.Id) ? Azul : Tela.Padrao;
            Ponto(p.X, p.Y, p.Crianca ? 'i' : p.Expedicao ? '&' : '@', cor, fundo);
        }

        // o cursor: fundo claro, com o símbolo que estiver embaixo
        var cxs = _cx - _camX; var cys = topo + _cy - _camY;
        if (cxs >= 0 && cxs < largura && cys >= topo && cys < topo + altura)
        {
            var c = t[cxs, cys];
            t.Por(cxs, cys, c.Letra == ' ' ? '+' : c.Letra, 0x000000, Dourado);
        }

        if (_mini) MiniMapa(t, e, topo, altura);
    }

    private void MiniMapa(Tela t, Estado e, int topo, int altura)
    {
        const int L = 36, A = 12;
        var x0 = t.Largura - L - 2; var y0 = topo;
        t.Caixa(x0 - 1, y0 - 0, L + 2, A + 2, "mini-mapa", 0x6a6a70);
        for (var j = 0; j < A; j++)
            for (var i = 0; i < L; i++)
            {
                var mx = (int)((i + 0.5) * e.Largura / L); var my = (int)((j + 0.5) * e.Altura / A);
                var v = e.Celula(mx, my);
                var cor = v == 255 ? 0x0d0e12 : _dados.Celulas.TryGetValue(v, out var s) ? (s.Mini >= 0 ? s.Mini : s.Cor) : 0x333333;
                t.Por(x0 + i, y0 + 1 + j, ' ', Tela.Padrao, cor);
            }
        foreach (var p in e.Gente)
            if (p.Andar == e.Andar && p.X < e.Largura && p.Y < e.Altura)
                t.Por(x0 + p.X * L / e.Largura, y0 + 1 + p.Y * A / e.Altura, '·', Branco, t[x0 + p.X * L / e.Largura, y0 + 1 + p.Y * A / e.Altura].Fundo);
        t.Por(x0 + _cx * L / Math.Max(1, e.Largura), y0 + 1 + _cy * A / Math.Max(1, e.Altura), '+', 0x000000, Dourado);
    }

    private void Rodape(Tela t, Estado e)
    {
        var q = e.Quadro;
        var y0 = t.Altura - 9;
        // separador com o que está sob o cursor
        for (var x = 0; x < t.Largura; x++) t.Por(x, y0, '─', 0x44454d);
        var v = e.Celula(_cx, _cy);
        var quem = e.Gente.Where(g => g.Andar == e.Andar && g.X == _cx && g.Y == _cy).Select(g => g.Nome).FirstOrDefault();
        var sel = e.Gente.FirstOrDefault(g => g.Id == _seguido);
        var info = $" ({_cx},{_cy}) {_dados.NomeDaCelula(v)}{(quem is null ? "" : " · " + quem)}{(sel is null ? "" : " · selecionado: " + sel.Nome)}{(_grupo.Count > 0 ? $" · grupo {_grupo.Count}" : "")} ";
        t.Texto(2, y0, info, Branco, Padrao(), t.Largura - 4);

        // crônica: as últimas linhas, a mais nova embaixo
        var linhas = q.Lista("cronica").Take(7).Select(c => c.Texto("texto")).Reverse().ToList();
        for (var i = 0; i < linhas.Count; i++)
        {
            var texto = linhas[i];
            t.Texto(1, y0 + 1 + (7 - linhas.Count) + i, texto, texto.Contains("(você)") ? Dourado : i == linhas.Count - 1 ? Branco : 0xb0b0b8, Padrao(), t.Largura - 2);
        }
        t.Texto(0, t.Altura - 1, " setas · Enter ordens · C obra · P pesquisa · D decide · M mini · Espaço pausa · 1-3 vel · Tab andar · H ajuda · Esc sai", Cinza, 0x23242b, t.Largura);
        for (var x = 0; x < t.Largura; x++) if (t[x, t.Altura - 1].Fundo < 0) t.Fundo(x, t.Altura - 1, 0x23242b);
    }

    private void DesenharJanela(Tela t, Janela j)
    {
        var linhasCab = j.Cabecalho.SelectMany(c => Quebrar(c, 70)).ToList();
        var itens = j.Itens.Select((it, i) => $"{Rotulos[Math.Min(i, Rotulos.Length - 1)]} {(it.Sub is not null ? it.Texto + " ›" : it.Texto)}").ToList();
        var largura = Math.Min(t.Largura - 2, Math.Max(40, new[] { j.Titulo.Length + 6 }.Concat(linhasCab.Select(l => l.Length + 4)).Concat(itens.Select(l => l.Length + 4)).Max()));
        var dica = j.Itens.Count > 0 ? j.Itens[j.Sel].Dica : "";
        var altura = Math.Min(t.Altura - 2, 2 + linhasCab.Count + (linhasCab.Count > 0 && itens.Count > 0 ? 1 : 0) + itens.Count + (dica.Length > 0 ? 2 : 0) + (itens.Count == 0 ? 1 : 0) + 1);
        var x = (t.Largura - largura) / 2; var y = Math.Max(1, (t.Altura - altura) / 2);
        t.Caixa(x, y, largura, altura, j.Titulo);
        var ly = y + 1;
        foreach (var l in linhasCab) t.Texto(x + 2, ly++, l, Branco, 0x15161b, largura - 4);
        if (linhasCab.Count > 0 && itens.Count > 0) ly++;
        for (var i = 0; i < itens.Count && ly < y + altura - 1; i++, ly++)
        {
            var item = j.Itens[i];
            var sel = i == j.Sel;
            t.Texto(x + 2, ly, itens[i], item.Desligado ? 0x66666e : sel ? 0x000000 : Branco, sel ? Dourado : 0x15161b, largura - 4);
            if (sel) for (var k = x + 2 + Math.Min(itens[i].Length, largura - 4); k < x + largura - 2; k++) t.Fundo(k, ly, Dourado);
        }
        if (dica.Length > 0 && ly + 1 < y + altura) t.Texto(x + 2, ly + 1, dica, 0xb0b0b8, 0x15161b, largura - 4);
        t.Texto(x + 2, y + altura - 1, " Esc volta ", Cinza, 0x15161b, 20);
    }
}
