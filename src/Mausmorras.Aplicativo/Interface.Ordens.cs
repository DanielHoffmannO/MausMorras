using System.Text.Json;

namespace Mausmorras.Aplicativo;

/// <summary>As ordens do menu do botão direito do navegador (js/menu/menu.js), como itens de teclado sobre o ponto do cursor.</summary>
sealed partial class Interface
{
    // preços só para mostrar (o servidor cobra e confere): os mesmos de js/menu/menu.js
    private const int PrecoFuria = 300, PrecoBencao = 120;
    private static readonly Dictionary<int, string> Construcoes = new()
    {
        [12] = "Abriga moradores.", [21] = "Dá comida à vila.", [22] = "Defende a vila contra invasores.", [23] = "Atira nos invasores que chegam perto.",
        [24] = "Cuida de quem está ferido.", [25] = "Oficina de armas e armaduras.", [26] = "Lugar de descanso e conversa.", [27] = "Cura a vila com uma bênção (uma vez por dia).",
        [36] = "Lugar de treino e de combate.", [37] = "Lugar de troca com mercadores.", [42] = "Guarda livros e abre pesquisas.", [43] = "Estátua que honra a vila.",
        [44] = "O castelo marca uma nova era da vila.", [45] = "Casa mais forte, de pedra.", [46] = "Mina de pedra e minérios.", [50] = "Píer para pescar e atracar barcos."
    };
    private static readonly Dictionary<int, (string Nome, int Madeira)> Demolivel = new() { [12] = ("a casa", 15), [45] = ("a casa de pedra", 20), [21] = ("a lavoura", 10), [23] = ("a torre", 40) };

    private List<int> Selecionados() => _grupo.Count > 0 ? [.. _grupo] : _seguido != 0 ? [_seguido] : [];

    private void MandarSelecionados(int x, int y)
    {
        if (_grupo.Count > 0) Enviar(new { cmd = "grupoordem", ids = string.Join(",", _grupo), x, y });
        else if (_seguido != 0) Enviar(new { cmd = "ordem", id = _seguido, x, y });
    }

    private Janela MenuDoPonto(Estado e, int x, int y)
    {
        var q = e.Quadro;
        var andar = e.Andar;
        var v = e.Celula(x, y);
        var cab = new List<string>();
        var itens = new List<Item>();
        var quem = Selecionados();
        var nomeGrupo = _grupo.Count > 0 ? $"o grupo ({_grupo.Count})" : "quem está selecionado";
        Item? Mandar(string texto, int ax, int ay) => quem.Count == 0 ? null : new Item(texto, () => MandarSelecionados(ax, ay));
        void Pôr(params Item?[] lista) { foreach (var i in lista) if (i is not null) itens.Add(i); }

        var guerreirasSel = quem.Select(id => e.Gente.FirstOrDefault(g => g.Id == id)).Where(g => g is { Oficio: 3, Crianca: false, Expedicao: false }).ToList();
        var guardar = guerreirasSel.Count > 0
            ? new Item($"guardar aqui ({(guerreirasSel.Count == 1 ? guerreirasSel[0]!.Nome : guerreirasSel.Count + " guerreiras")})", () => { foreach (var g in guerreirasSel) Enviar(new { cmd = "guardar", id = g!.Id, x, y }); }, Dica: "a guerreira fica de guarda neste ponto por um dia")
            : null;
        var posto = andar == 0 ? new Item("chamar guerreiras para vigiar aqui", () => Enviar(new { cmd = "posto", x, y }), Dica: "até 4 guerreiras livres vigiam este ponto por 3 dias", Aviso: "Chamar as guerreiras livres mais perto para vigiar aqui por 3 dias?") : null;
        var foco = q.Int("foco");
        var colheita = new Item("priorizar colheita (foco da vila)", () => Enviar(new { cmd = "foco", opcao = 1 }), Desligado: foco == 1, Dica: foco == 1 ? "a vila já está em foco de colheita" : "muda o foco da vila para colheita");
        var expedicaoTotal = q.Int("expedicaoTotal");
        var tesouro = q.Int("tesouro");

        // o que está sob o cursor: monstro, pessoa, construção ou chão (a mesma ordem do navegador)
        int[]? monstro = null;
        foreach (var m in q.Lista("monstros"))
        {
            var l = Math.Max(1, m.Item(3, 1));
            if (x >= m.Item(0) && x < m.Item(0) + l && y >= m.Item(1) && y < m.Item(1) + l) { monstro = [m.Item(0), m.Item(1), m.Item(2), l, m.Item(4, 100)]; break; }
        }
        var morador = e.Gente.Where(g => g.Andar == andar && Math.Abs(g.X - x) <= 1 && Math.Abs(g.Y - y) <= 1).OrderBy(g => Math.Abs(g.X - x) + Math.Abs(g.Y - y)).FirstOrDefault();

        if (monstro is not null)
        {
            var (mx, my, esp, l, vida) = (monstro[0], monstro[1], monstro[2], monstro[3], monstro[4]);
            var nome = _dados.Monstros.TryGetValue(esp, out var s) ? s.Nome : "monstro";
            var chefe = q.Lista("chefesVivos").FirstOrDefault(c => c.Int("andar") == andar && c.Int("x") >= mx && c.Int("x") < mx + l && c.Int("y") >= my && c.Int("y") < my + l);
            var cx = mx + l / 2; var cy = my + l / 2;
            var perto = e.Gente.Where(g => g is { Andar: var a, Oficio: 3, Crianca: false, Expedicao: false } && a == andar)
                .OrderBy(g => Math.Abs(g.X - cx) + Math.Abs(g.Y - cy)).Take(5).ToList();
            var pct = chefe.ValueKind == JsonValueKind.Object ? 100 * chefe.Int("vida") / Math.Max(1, chefe.Int("vidaMaxima")) : vida;
            cab.Add($"{(chefe.ValueKind == JsonValueKind.Object ? "★ " + chefe.Texto("nome") : nome)} · vida {pct}% · tamanho {l}x{l}");
            Pôr(new Item(expedicaoTotal > 0 ? "expedição já em marcha" : "mandar a expedição (elite)", () => Enviar(new { cmd = "expedicao", andar }), Desligado: expedicaoTotal > 0, Dica: "manda a elite descansada enfrentar os chefes deste lugar"),
                new Item($"mandar as {(perto.Count > 0 ? perto.Count : 5)} guerreiras mais perto", () => Enviar(new { cmd = "grupoordem", ids = string.Join(",", perto.Select(g => g.Id)), x = cx, y = cy }), Desligado: perto.Count == 0, Dica: perto.Count == 0 ? "nenhuma guerreira livre neste andar" : ""),
                Mandar($"caçar: mandar {nomeGrupo} até lá", cx, cy),
                new Item($"fúria de batalha · {PrecoFuria}", () => Enviar(new { cmd = "furia" }), Desligado: expedicaoTotal == 0 || tesouro < PrecoFuria,
                    Dica: expedicaoTotal == 0 ? "só vale com a expedição em marcha" : tesouro < PrecoFuria ? "falta tesouro" : "cura a expedição e a deixa mais forte", Aviso: $"Gastar {PrecoFuria} de tesouro na fúria de batalha da expedição?"));
        }
        else if (morador is not null)
        {
            var h = morador;
            var oficio = h.Crianca ? "criança" : h.Oficio < _dados.Oficios.Count ? _dados.Oficios[h.Oficio].Nome : "?";
            cab.Add($"{h.Nome} · {oficio} · vida {h.Vida}/{h.VidaMaxima}");
            if (h.Acao.Length > 0) cab.Add(h.Acao);
            Pôr(new Item("seguir (selecionar)", () => { _seguido = h.Id; _grupo.Clear(); }),
                new Item(_grupo.Contains(h.Id) ? "tirar do grupo" : "juntar ao grupo", () => { if (!_grupo.Remove(h.Id)) { _grupo.Add(h.Id); if (_seguido != 0) { _grupo.Add(_seguido); _seguido = 0; } } }));
            if (!h.Crianca)
            {
                var ofs = _dados.Oficios.Select((o, i) => new Item(o.Nome + (h.Oficio == i ? " (atual)" : ""), () => Enviar(new { cmd = "oficio", id = h.Id, oficio = i }), Desligado: h.Oficio == i)).ToList();
                Pôr(new Item("mudar ofício", Sub: new Janela("Mudar ofício de " + h.Nome, [], ofs)),
                    andar == 0 && !h.Expedicao ? new Item("chamar para a praça", () => Enviar(new { cmd = "praca", id = h.Id }), Dica: "vai a pé até a praça, espera um pouco e volta ao trabalho") : null,
                    new Item("mandar descansar", () => Enviar(new { cmd = "descansar", id = h.Id }), Dica: "vai para casa, come e descansa antes de voltar ao trabalho"),
                    h.Oficio == 3 && !h.Expedicao ? new Item("guardar aqui (onde ela está)", () => Enviar(new { cmd = "guardar", id = h.Id, x = h.X, y = h.Y })) : null,
                    new Item("conversar", () => Enviar(new { cmd = "conversar", id = h.Id })));
            }
            if (!quem.Contains(h.Id)) Pôr(Mandar($"mandar {nomeGrupo} para lá", h.X, h.Y));
            Pôr(new Item("ver ficha", Sub: FichaDe(e, h)));
        }
        else if (v == 58)
        {
            cab.Add("Fogo");
            cab.Add("A vila foge e apaga sozinha; água e pedra seguram as chamas. Fique longe.");
            Pôr(Mandar($"mandar {nomeGrupo} para lá", x, y));
        }
        else if (Construcoes.TryGetValue(v, out var descricao) && andar == 0)
        {
            cab.Add(_dados.NomeDaCelula(v));
            cab.Add(descricao);
            var reforcada = q.Lista("reforcadas").Any(r => r.Item(0) == x && r.Item(1) == y);
            Pôr(v == 23 ? new Item(reforcada ? "torre já reforçada" : "reforçar · 60 de madeira", () => Enviar(new { cmd = "lugar", acao = "reforcar", x, y }), Desligado: reforcada) : null,
                v == 27 ? new Item($"abençoar · {PrecoBencao} de tesouro", () => Enviar(new { cmd = "lugar", acao = "bencao", x, y }), Desligado: !q.Bool("bencaoPronta") || tesouro < PrecoBencao,
                    Dica: !q.Bool("bencaoPronta") ? "já abençoou hoje" : tesouro < PrecoBencao ? "falta tesouro" : "", Aviso: $"Gastar {PrecoBencao} de tesouro na bênção do templo?") : null,
                v == 21 ? colheita : null,
                Mandar($"mandar {nomeGrupo} para lá", x, y),
                posto,
                Demolivel.TryGetValue(v, out var dem) ? new Item($"demolir · devolve {dem.Madeira} de madeira", () => Enviar(new { cmd = "demolir", x, y }), Dica: "só casas, lavouras e torres soltas", Aviso: $"Demolir {dem.Nome}? Devolve {dem.Madeira} de madeira; o resto se perde.") : null);
            var perto = e.Gente.Where(g => g.Andar == andar && Math.Abs(g.X - x) <= 8 && Math.Abs(g.Y - y) <= 8).Take(8).Select(g => $"{g.Nome} · {g.Acao}").ToList();
            Pôr(new Item("ver quem está por perto", Sub: new Janela("Por perto", perto.Count > 0 ? perto : ["ninguém por perto agora"], [])));
        }
        else
        {
            cab.Add($"{_dados.NomeDaCelula(v)} ({x},{y})");
            Pôr(Mandar($"mandar {nomeGrupo} para lá", x, y), guardar, posto);
            if (andar == 0)
            {
                Pôr(new Item("construir aqui", Sub: new Janela($"Construir em {x},{y}", [$"madeira {q.Int("madeira")} · tesouro {tesouro}"], ObrasEm(x, y))),
                    v is 13 or 18 ? colheita : null);
                var focos = q.Lista("focos").Select(f => f.GetString() ?? "").ToList();
                if (focos.Count > 0)
                    Pôr(new Item("foco da vila", Sub: new Janela("Foco da vila", [], focos.Select((nome, i) => new Item(nome + (foco == i ? " (atual)" : ""), () => Enviar(new { cmd = "foco", opcao = i }), Desligado: foco == i)).ToList())));
            }
        }
        if (_seguido != 0 || _grupo.Count > 0) Pôr(new Item("soltar a seleção", () => { _seguido = 0; _grupo.Clear(); }));
        return new Janela("Ordens", cab, itens);
    }

    private Janela FichaDe(Estado e, Pessoa p)
    {
        var h = e.Quadro.Lista("habitantes").FirstOrDefault(x => x.ValueKind == JsonValueKind.Object && x.Int("id") == p.Id);
        var linhas = new List<string>();
        if (h.ValueKind == JsonValueKind.Object)
        {
            linhas.Add($"{h.Texto("nome")} · {(p.Crianca ? "criança" : p.Oficio < _dados.Oficios.Count ? _dados.Oficios[p.Oficio].Nome : "?")} · {h.Int("idade")} anos · nível {h.Int("nivel")}");
            if (h.Texto("titulo") is { Length: > 0 } t) linhas.Add("título: " + t);
            linhas.Add($"vida {h.Int("vida")}/{h.Int("vidaMaxima")} · fome {h.Int("fome")}% · arma {h.Int("arma")} · armadura {h.Int("armadura")}");
            linhas.Add("agora: " + h.Texto("acao"));
            if (h.Campo("parentes") is { } par)
            {
                foreach (var (rotulo, campo) in new[] { ("mãe", "mae"), ("pai", "pai"), ("cônjuge", "conjuge"), ("rival", "rival") })
                    if (par.Texto(campo) is { Length: > 0 } nome) linhas.Add($"{rotulo}: {nome}");
                var filhos = par.Lista("filhos").Select(f => f.GetString()).ToList();
                if (filhos.Count > 0) linhas.Add("filhos: " + string.Join(", ", filhos));
            }
            if (h.Texto("pagina") is { Length: > 0 } pagina) linhas.AddRange(Quebrar(pagina, 66));
        }
        else linhas.Add(p.Nome);
        return new Janela("Ficha", linhas, []);
    }
}
