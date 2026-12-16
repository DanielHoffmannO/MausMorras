using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

/// <summary>O que o jogador pode fazer: dar ordens, mudar ofícios, construir e invocar eventos.</summary>
public sealed partial class Mundo
{
    private const int LimiteMaximoDePessoas = 360;

    private Habitante? Adulto(int id) => Habitantes.FirstOrDefault(h => h.Id == id && !h.Crianca);

    /// <summary>Larga o que estava fazendo, pra obedecer ao jogador.</summary>
    private static void Interromper(Habitante h)
    {
        h.Ordem.Clear();
        h.Voltando = false;
        h.Treino = 0;
        h.Expedicao = false;
    }

    /// <summary>Larga o que fazia e passa a seguir o caminho (a ordem direta, em grupo ou de missão).</summary>
    private static void Marchar(Habitante h, IEnumerable<Posicao> caminho)
    {
        Interromper(h);
        foreach (var p in caminho) h.Ordem.Enqueue(p);
    }

    public void Ordenar(int id, Posicao destino)
    {
        var h = Adulto(id);
        if (h is null || !Andares[h.Andar].Mapa.DentroDosLimites(destino.X, destino.Y)) return;

        var caminho = Andares[h.Andar].CaminhoAte(h.Posicao, destino);
        Marchar(h, caminho);
        _chamados.Remove(id);
        if (caminho.Count == 0) Anotar($"(você) {h.Nome} não consegue chegar lá.", Em(h));
    }

    /// <summary>Ordem em grupo: todos vão pro mesmo lugar, com uma linha só na crônica.</summary>
    public void OrdenarGrupo(IEnumerable<int> ids, Posicao destino)
    {
        var enviados = 0;
        foreach (var id in ids.Take(120))
        {
            var h = Adulto(id);
            if (h is null || !Andares[h.Andar].Mapa.DentroDosLimites(destino.X, destino.Y)) continue;
            var caminho = Andares[h.Andar].CaminhoAte(h.Posicao, destino);
            if (caminho.Count == 0) continue;
            Marchar(h, caminho);
            _chamados.Remove(id);
            enviados++;
        }
        if (enviados > 0) Anotar($"(você) {enviados} pessoas marcham juntas.", new Lugar(0, destino.X, destino.Y));
    }

    public void MudarOficioDoGrupo(IEnumerable<int> ids, Oficio oficio)
    {
        var trocados = 0;
        foreach (var id in ids.Take(120))
        {
            var h = Adulto(id);
            if (h is null || h.Oficio == oficio) continue;
            TrocarOficio(h, oficio);
            h.EscolhidoPeloJogador = true;
            trocados++;
        }
        if (trocados > 0) Anotar($"(você) {trocados} pessoas mudam de ofício.");
    }

    public void MudarOficio(int id, Oficio oficio)
    {
        var h = Adulto(id);
        if (h is null || h.Oficio == oficio) return;

        TrocarOficio(h, oficio);
        h.EscolhidoPeloJogador = true;
        Anotar($"(você) {h.NomeCompleto} agora é {NomeDoOficio(h)}.", Em(h));
    }

    public void ConstruirEm(string tipo, Posicao p)
    {
        if (tipo == "pier") { ConstruirPier(p, jogador: true); return; }
        var cara = tipo switch { "biblioteca" => TipoDeCelula.Biblioteca, "estatua" => TipoDeCelula.Estatua, "castelo" => TipoDeCelula.Castelo, _ => (TipoDeCelula?)null };
        if (cara is { } obra)
        {
            var (l, a, m, t) = ObraCara(obra)!.Value;
            if (JaExiste(obra)) { Anotar($"(você) Só pode haver uma obra assim: {tipo}."); return; }
            if (Madeira < m || Tesouro < t) { Anotar($"(você) {char.ToUpper(tipo[0])}{tipo[1..]} custa {m} de madeira e {t} de tesouro."); return; }
            if (!LoteLivre(p.X, p.Y, l, a) || !ErguerCaro(obra, p)) Anotar($"(você) Não dá pra construir {tipo} ali.");
            return;
        }

        var (largura, altura, custo) = tipo switch
        {
            "casa" => (2, 2, 30),
            "lavoura" => (6, 2, 20),
            "torre" => (1, 1, 80),
            _ => (0, 0, 0)
        };
        if (largura == 0) return;
        if (Madeira < custo) { Anotar($"(você) Falta madeira: {tipo} custa {custo}."); return; }
        if (!LoteLivre(p.X, p.Y, largura, altura)) { Anotar($"(você) Não dá pra construir {tipo} ali."); return; }

        switch (tipo)
        {
            case "casa": ConstruirCasa(p); break;
            case "lavoura": PlantarLavoura(p); break;
            default: Edificar(TipoDeCelula.Torre, p); break;
        }
        Madeira -= custo;
        Anotar($"(você) {char.ToUpper(tipo[0])}{tipo[1..]} construída.", Em(0, p));
    }

    public void InvocarPoder(string poder)
    {
        switch (poder)
        {
            case "invasao": Invadir(); break;
            case "desabamento": Desabar(); break;
            case "dragao":
                if (Andares[_andarDoDragao].TemDragao) Anotar("(você) O dragão já está acordado.");
                else { NascerMonstro(_andarDoDragao, Especie.Dragao); Anotar("(você) Um dragão desperta nas profundezas!", OndeEstaODragao()); }
                break;
            case "comida": Comida += 500; Anotar("(você) Chove comida do céu: +500."); break;
            case "madeira": Madeira += 500; Anotar("(você) Uma floresta inteira tomba: +500 de madeira."); break;
            case "tesouro": Tesouro += 500; Anotar("(você) Um baú sem dono aparece: +500 de tesouro."); break;
            case "cura":
                foreach (var h in Habitantes) { h.Vida = h.VidaMaxima; h.Fome = 0; }
                Anotar("(você) Uma luz cura todos e mata a fome.");
                break;
            case "bencao":
                foreach (var h in Habitantes.Where(h => !h.Crianca)) { h.Nivel++; h.Vida = h.VidaMaxima; }
                Anotar("(você) Uma bênção: todos sobem de nível.");
                break;
            case "imigrantes":
                for (var i = 0; i < 10 && Habitantes.Count < LimiteMaximoDePessoas; i++) Habitantes.Add(NovoHabitante(crianca: false));
                Anotar("(você) Dez forasteiros chegam à vila.");
                break;
            case "monstros":
                for (var n = 1; n < Andares.Count; n++)
                    for (var i = 0; i < 10; i++) NascerMonstro(n);
                Anotar("(você) As cavernas se enchem de monstros.");
                break;
        }
    }
}
