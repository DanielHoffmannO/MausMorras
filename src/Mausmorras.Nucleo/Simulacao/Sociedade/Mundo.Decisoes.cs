namespace Mausmorras.Nucleo.Simulacao;

/// <summary>Uma escolha que a vila deixa na mão de quem joga. A segunda opção é a prudente: vale se o prazo acabar.</summary>
public sealed record Decisao(int Id, string Titulo, string Texto, string Aceitar, string Recusar, long Prazo, PesoDaDecisao Peso);

/// <summary>De vez em quando acontece algo que a vila não resolve sozinha.</summary>
public sealed partial class Mundo
{
    public const int PrazoDaDecisao = 450;
    private const int PrecoDoBau = 500, ComidaDaFesta = 300, ComidaDoResgate = 100;

    private int _decisoes;
    private Action<bool>? _efeito;

    /// <summary>Não vai pro save: um reinício só perde a pergunta que estava na tela.</summary>
    public Decisao? DecisaoPendente { get; private set; }

    private void CuidarDasDecisoes()
    {
        if (DecisaoPendente is { } d)
        {
            if (Ciclo >= d.Prazo) { Anotar($"(prazo) Sem resposta em \"{d.Titulo}\": vale a opção prudente, {d.Recusar.ToLower()}."); DecisaoExpirou = true; Decidir(d.Id, aceitar: false); DecisaoExpirou = false; }
        }
        else if (Ciclo % CiclosPorDia == 150 && _random.Next(2) == 0) Perguntar();
    }

    /// <summary>Sorteia entre as situações que fazem sentido agora.</summary>
    private void Perguntar()
    {
        var possiveis = new List<Action> { ChegamRefugiados };
        if (Tesouro >= PrecoDoBau) possiveis.Add(ApareceMercador);
        if (Comida >= ComidaDaFesta + 200) possiveis.Add(PedemFesta);
        if (Comida >= ComidaDoResgate && Habitantes.Any(h => h.Andar > 0)) possiveis.Add(PedemSocorro);
        if (Cidades.Count > 0 && Comida >= 200) possiveis.Add(VizinhaPedeAjuda);
        if (Cidades.Any(c => !c.Aliada && c.Estagio >= 1 && c.RancorAte <= Ciclo) && Tesouro >= PrecoDaAlianca) possiveis.Add(PropoemAlianca);
        if (Comida >= 150) possiveis.Add(ChegamPeregrinos);
        possiveis[_random.Next(possiveis.Count)]();
    }

    private void Propor(string titulo, string texto, string aceitar, string recusar, PesoDaDecisao peso, Action<bool> efeito)
    {
        DecisaoPendente = new Decisao(++_decisoes, titulo, texto, aceitar, recusar, Ciclo + PrazoDaDecisao, peso);
        _efeito = efeito;
    }

    public void Decidir(int id, bool aceitar)
    {
        if (DecisaoPendente is not { } d || d.Id != id) return;
        DecisaoPendente = null;
        if (Ciclo < d.Prazo) Anotar($"(você) {d.Titulo}: {(aceitar ? d.Aceitar : d.Recusar).ToLower()}.");
        var efeito = _efeito;
        _efeito = null;
        efeito?.Invoke(aceitar);
    }

    private void ChegamRefugiados()
    {
        var quantos = _random.Next(4, 11);
        Propor("Gente no portão", $"{quantos} refugiados pedem abrigo. Comem do celeiro, e ninguém sabe o que trazem consigo.",
            "Acolher", "Mandar seguir",
            new PesoDaDecisao(Custa(0, quantos * 20, $"+{quantos} moradores", 1, vidas: true, nota: "1 chance em 4 de febre"), OpcaoPeso.Nada("os refugiados vão embora")), aceitar =>
            {
                if (!aceitar) { Anotar("Os refugiados seguem viagem."); return; }
                for (var i = 0; i < quantos && Habitantes.Count < LimiteMaximoDePessoas; i++) Habitantes.Add(NovoHabitante(crianca: false));
                Comida = Math.Max(0, Comida - quantos * 20);
                if (_random.Next(4) != 0) { Anotar($"** {quantos} refugiados ganham um lar na vila. **", Praca); return; }
                foreach (var h in Habitantes.Where(_ => _random.Next(5) == 0)) Ferir(h, 0.5, "da febre dos refugiados");
                Anotar($"!! Os {quantos} acolhidos trouxeram uma febre.");
            });
    }

    private void ApareceMercador()
    {
        Propor("Mercador encapuzado", $"Vende um baú trancado por {PrecoDoBau} de tesouro e jura que há armas dentro.",
            "Comprar", "Recusar",
            new PesoDaDecisao(Custa(PrecoDoBau, 0, "armas para até 10 guerreiras", 2, vidas: true, nota: "1 chance em 3 de ser armadilha com monstros"), OpcaoPeso.Nada()), aceitar =>
            {
                if (!aceitar) { Anotar("O mercador encapuzado vai embora resmungando."); return; }
                if (Tesouro < PrecoDoBau) { Anotar("Já não há tesouro pra pagar o mercador."); return; }
                Tesouro -= PrecoDoBau;
                if (_random.Next(3) == 0) { Anotar("!! O baú era um chamariz: monstros vêm atrás dele!"); Invadir(); return; }
                var armadas = Habitantes.Where(h => h.Oficio == Oficio.Guerreira && !h.Crianca).OrderBy(h => h.Arma + h.Armadura).Take(10).ToList();
                foreach (var h in armadas)
                {
                    h.Arma = Math.Min(8, h.Arma + 2);
                    h.Armadura = Math.Min(8, h.Armadura + 1);
                }
                Anotar($"** O baú era bom: {armadas.Count} guerreiras saem armadas. **", Praca);
            });
    }

    private void PedemFesta()
    {
        Propor("A praça quer festa", $"Uma festa gasta {ComidaDaFesta} de comida; todos se fartam e aprendem uns com os outros.",
            "Festejar", "Guardar comida",
            new PesoDaDecisao(Custa(0, ComidaDaFesta, "todos sem fome e com experiência", 0), OpcaoPeso.Nada("a comida fica no celeiro")), aceitar =>
            {
                if (!aceitar) { Anotar("A festa fica pra depois."); return; }
                Comida = Math.Max(0, Comida - ComidaDaFesta);
                foreach (var h in Habitantes)
                {
                    h.Fome = 0;
                    if (!h.Crianca) GanharExperiencia(h, h.Nivel * 2);
                }
                Anotar("** A vila festeja até o amanhecer. **", Praca);
                AnimarComFesta();
            });
    }

    private void VizinhaPedeAjuda()
    {
        var cidade = Cidades[_random.Next(Cidades.Count)];
        Propor($"{cidade.Nome} pede ajuda", $"Monstros cercam {cidade.Nome}. Mandar mantimentos custa 200 de comida.",
            "Ajudar", "Não podemos",
            new PesoDaDecisao(Custa(0, 200, $"{cidade.Gente * 5} de tesouro de volta", 0), Custa(0, 0, "poupa a comida", 1, vidas: true, nota: $"a cidade perde {cidade.Gente / 3} moradores")), aceitar =>
            {
                if (aceitar)
                {
                    Comida = Math.Max(0, Comida - 200);
                    Tesouro += cidade.Gente * 5;
                    Anotar($"** {cidade.Nome} resiste e paga a ajuda com {cidade.Gente * 5} de tesouro. **", Em(0, Centro(cidade)));
                    return;
                }
                var mortos = cidade.Gente / 3;
                cidade.Gente -= mortos;
                Anotar($"!! {cidade.Nome} enfrenta o cerco sozinha e perde {mortos} moradores.", Em(0, Centro(cidade)));
            });
    }

    private void PedemSocorro()
    {
        var abaixo = Habitantes.Where(h => h.Andar > 0).ToList();
        var andar = abaixo[_random.Next(abaixo.Count)].Andar;
        var presos = abaixo.Where(h => h.Andar == andar).Take(5).Select(h => h.Id).ToHashSet();
        var nome = Andares[andar].Nome;
        Propor("Sinais de fumaça", $"{presos.Count} dos nossos estão cercados na caverna {nome}. O resgate custa {ComidaDoResgate} de comida.",
            "Resgatar", "Que se virem",
            new PesoDaDecisao(Custa(0, ComidaDoResgate, $"{presos.Count} moradores voltam para a vila", 0), Custa(0, 0, "poupa a comida", 2, vidas: true, nota: "os cercados ficam feridos")), aceitar =>
            {
                var vivos = Habitantes.Where(h => presos.Contains(h.Id) && h.Andar == andar).ToList();
                if (!aceitar)
                {
                    foreach (var h in vivos) Ferir(h, 0.6, "sem socorro");
                    Anotar($"!! Ninguém desce pra ajudar os cercados em {nome}.", vivos.Count > 0 ? Em(vivos[0]) : null);
                    return;
                }
                Comida = Math.Max(0, Comida - ComidaDoResgate);
                foreach (var h in vivos)
                {
                    Interromper(h);
                    Mudar(h, 0, Andares[0].Chegada);
                    h.Vida = h.VidaMaxima;
                    h.Fome = 0;
                }
                Anotar($"** O resgate traz {vivos.Count} de volta da caverna {nome}. **", Praca);
            });
    }
}
