using System.Text.Json;

namespace Mausmorras.Aplicativo;

/// <summary>
/// A tela do terminal e suas teclas. Só LÊ o quadro (o mesmo do navegador) e MANDA comandos (o mesmo json do navegador): nenhuma regra de jogo mora aqui.
/// Os preços e textos das ordens espelham os de wwwroot/js/menu.js; o servidor confere de novo e responde pela crônica.
/// </summary>
sealed partial class Interface
{
    private readonly Fonte _fonte;
    private readonly Dados _dados;

    private int _cx = -1, _cy = -1;        // cursor do teclado (célula do mapa)
    private int _camX, _camY;               // canto da vista
    private bool _mini = true;
    private int _seguido;                   // pessoa selecionada (0 = ninguém)
    private readonly HashSet<int> _grupo = new();
    private Janela? _janela;
    private int _andarDoCursor = -1;
    private int _mapaL = 80, _mapaA = 20;   // tamanho da vista, atualizado a cada desenho

    public bool Sair { get; private set; }
    public Interface(Fonte fonte, Dados dados) { _fonte = fonte; _dados = dados; }

    public (int X, int Y) Cursor => (_cx, _cy);
    public bool JanelaAberta => _janela is not null;

    private void Enviar(object comando) => _fonte.Enviar(JsonSerializer.Serialize(comando));

    // ------------------------------------------------------------------ teclas

    public void Tecla(ConsoleKey tecla, char letra, bool shift = false)
    {
        var estado = _fonte.Atual;
        if (_janela is { } j) { TeclaDaJanela(j, tecla, letra); return; }
        var passo = shift ? 8 : 1;
        switch (tecla)
        {
            case ConsoleKey.LeftArrow: Mover(-passo, 0); return;
            case ConsoleKey.RightArrow: Mover(passo, 0); return;
            case ConsoleKey.UpArrow: Mover(0, -passo); return;
            case ConsoleKey.DownArrow: Mover(0, passo); return;
            case ConsoleKey.PageUp: Mover(0, -_mapaA / 2); return;
            case ConsoleKey.PageDown: Mover(0, _mapaA / 2); return;
            case ConsoleKey.Enter: if (estado is not null) _janela = MenuDoPonto(estado, _cx, _cy); return;
            case ConsoleKey.Tab: TrocarDeAndar(estado); return;
            case ConsoleKey.Escape:
                if (_seguido != 0 || _grupo.Count > 0) { _seguido = 0; _grupo.Clear(); } else Sair = true;
                return;
            case ConsoleKey.Spacebar: Enviar(new { velocidade = (estado?.Quadro.Int("velocidade") ?? 1) == 0 ? 1 : 0 }); return;
        }
        switch (char.ToLowerInvariant(letra))
        {
            case ' ': Enviar(new { velocidade = (estado?.Quadro.Int("velocidade") ?? 1) == 0 ? 1 : 0 }); break;
            case '1': Enviar(new { velocidade = 1 }); break;
            case '2': Enviar(new { velocidade = 3 }); break;
            case '3': Enviar(new { velocidade = 10 }); break;
            case 'm': _mini = !_mini; break;
            case 'c': if (estado is not null) _janela = MenuDeConstruir(estado); break;
            case 'p': if (estado is not null) _janela = JanelaDePesquisas(estado); break;
            case 'd': if (estado is not null) _janela = JanelaDeDecisao(estado); break;
            case 'o': case '.': if (estado is not null) _janela = MenuDoPonto(estado, _cx, _cy); break;
            case 'f': IrAoSelecionado(estado); break;
            case 'v': IrAoInvasor(estado); break;
            case 'x': _seguido = 0; _grupo.Clear(); break;
            case 'h': case '?': _janela = JanelaDeAjuda(); break;
            case 'q': Sair = true; break;
        }
    }

    private void Mover(int dx, int dy)
    {
        var e = _fonte.Atual;
        if (e is null) return;
        _cx = Math.Clamp(_cx + dx, 0, Math.Max(0, e.Largura - 1));
        _cy = Math.Clamp(_cy + dy, 0, Math.Max(0, e.Altura - 1));
    }

    private void TrocarDeAndar(Estado? e)
    {
        var n = e?.Quadro.Lista("andares").Count() ?? 1;
        if (n <= 1) return;
        Enviar(new { andar = (e!.Andar + 1) % n });
    }

    private void IrAoSelecionado(Estado? e)
    {
        var p = e?.Gente.FirstOrDefault(g => g.Id == _seguido);
        if (p is null) return;
        if (p.Andar != e!.Andar) Enviar(new { andar = p.Andar });
        (_cx, _cy, _andarDoCursor) = (p.X, p.Y, p.Andar);
    }

    private void IrAoInvasor(Estado? e)
    {
        var inv = e?.Quadro.Extra("hud")?.Campo("invasor");
        if (inv is null) return;
        if (e!.Andar != 0) Enviar(new { andar = 0 });
        (_cx, _cy, _andarDoCursor) = (inv.Value.Item(0), inv.Value.Item(1), 0);
    }

    // ------------------------------------------------------------------ janelas (menus, painéis)

    private sealed record Item(string Texto, Action? Fazer = null, Janela? Sub = null, bool Desligado = false, string Dica = "", string? Aviso = null);

    private sealed class Janela(string titulo, List<string> cabecalho, List<Item> itens, Janela? pai = null)
    {
        public string Titulo = titulo;
        public List<string> Cabecalho = cabecalho;
        public List<Item> Itens = itens;
        public Janela? Pai = pai;
        public int Sel;
    }

    private const string Rotulos = "123456789abcdefghijklmnopqrstuvwxyz";

    private void TeclaDaJanela(Janela j, ConsoleKey tecla, char letra)
    {
        switch (tecla)
        {
            case ConsoleKey.Escape: _janela = j.Pai; return;
            case ConsoleKey.UpArrow: if (j.Itens.Count > 0) j.Sel = (j.Sel + j.Itens.Count - 1) % j.Itens.Count; return;
            case ConsoleKey.DownArrow: if (j.Itens.Count > 0) j.Sel = (j.Sel + 1) % j.Itens.Count; return;
            case ConsoleKey.Enter: if (j.Itens.Count > 0) Escolher(j, j.Itens[j.Sel]); return;
        }
        var i = Rotulos.IndexOf(char.ToLowerInvariant(letra));
        if (i >= 0 && i < j.Itens.Count) { j.Sel = i; Escolher(j, j.Itens[i]); }
        else if (char.ToLowerInvariant(letra) == 'q' && j.Itens.Count == 0) _janela = null;
    }

    private void Escolher(Janela j, Item item)
    {
        if (item.Desligado) return;
        if (item.Sub is { } sub) { sub.Pai = j; _janela = sub; return; }
        if (item.Aviso is { } aviso)
        {
            var fazer = item.Fazer;
            _janela = new Janela("Confirmar", [aviso], [new Item("sim", () => fazer?.Invoke()), new Item("não")], j);
            return;
        }
        _janela = null;
        item.Fazer?.Invoke();
    }

    private Janela JanelaDeAjuda() => new("Teclas", [
        "setas: mover o cursor (Shift: 8 casas)   PgUp/PgDn: rolar",
        "Enter ou O: ordens e informações do ponto sob o cursor",
        "C: construir no cursor   P: pesquisas e festas   D: decisão pendente",
        "M: mini-mapa   Espaço: pausa   1/2/3: velocidade 1x, 3x, 10x",
        "Tab: trocar de andar   F: ir à pessoa selecionada   V: ir ao invasor",
        "X: soltar a seleção   Esc: soltar a seleção, depois sair",
        "Dentro de um menu: número/letra ou setas e Enter; Esc volta."], []);

    private Janela JanelaDeDecisao(Estado e)
    {
        var d = e.Quadro.Campo("decisao");
        if (d is null) return new Janela("Decisões", ["Nenhuma decisão pendente."], []);
        var id = d.Value.Int("id");
        return new Janela(d.Value.Texto("titulo", "Decisão"),
            [.. Quebrar(d.Value.Texto("texto"), 66), "", $"tempo restante: {d.Value.Int("resta")}%"],
            [new Item("aceitar: " + d.Value.Texto("aceitar"), () => Enviar(new { cmd = "decidir", id, aceitar = 1 })),
             new Item("recusar: " + d.Value.Texto("recusar"), () => Enviar(new { cmd = "decidir", id, aceitar = 0 }))]);
    }

    private Janela JanelaDePesquisas(Estado e)
    {
        var q = e.Quadro;
        var falta = q.Extra("pesquisasfalta")?.EnumerateArray().Select(x => x.GetString() ?? "").ToArray() ?? [];
        var atual = q.Int("pesquisaAtual", -1);
        var cab = new List<string> { $"tesouro {q.Int("tesouro")} · madeira {q.Int("madeira")}" };
        if (q.Texto("festa") is { Length: > 0 } festa) cab.Add("festa em andamento: " + festa);
        if (atual >= 0) cab.Add($"pesquisando agora (faltam {q.Int("pesquisaRestam")} dias)");
        var itens = new List<Item>();
        var i = 0;
        foreach (var p in q.Lista("pesquisas"))
        {
            var n = i;
            var pronta = p.Bool("pronta");
            var motivo = pronta ? "já pesquisada" : n == atual ? "em andamento" : n < falta.Length ? falta[n] : "";
            itens.Add(new Item($"{(pronta ? "✓ " : "")}{p.Texto("nome")} · {p.Int("madeira")}m {p.Int("tesouro")}t {p.Int("dias")}d · {p.Texto("efeito")}",
                () => Enviar(new { cmd = "pesquisar", opcao = n }), Desligado: pronta || n == atual || motivo.Length > 0, Dica: motivo));
            i++;
        }
        return new Janela("Pesquisas", cab, itens);
    }

    private Janela MenuDeConstruir(Estado e) => new($"Construir em {_cx},{_cy}", e.Andar == 0 ? [$"madeira {e.Quadro.Int("madeira")} · tesouro {e.Quadro.Int("tesouro")}"] : ["só dá para construir na vila (andar 0)"],
        e.Andar != 0 ? [] : ObrasEm(_cx, _cy));

    private List<Item> ObrasEm(int x, int y) => _dados.Obras.Select(o =>
    {
        var caro = o.Tipo is "biblioteca" or "estatua" or "castelo";
        return new Item(o.Rotulo, () => Enviar(new { cmd = "construir", tipo = o.Tipo, x, y }),
            Aviso: caro ? $"Construir {o.Rotulo.Split(" · ")[0].ToLowerInvariant()} aqui? Gasta tesouro e madeira." : null);
    }).ToList();

    private static List<string> Quebrar(string texto, int largura)
    {
        var linhas = new List<string>();
        var atual = "";
        foreach (var palavra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (atual.Length + palavra.Length + 1 > largura && atual.Length > 0) { linhas.Add(atual); atual = ""; }
            atual += (atual.Length > 0 ? " " : "") + palavra;
        }
        if (atual.Length > 0) linhas.Add(atual);
        return linhas;
    }
}
