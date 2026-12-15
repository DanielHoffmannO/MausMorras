using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Bichos do pântano: existem, mordem quem chega perto, morrem pra quem revida e um save sem eles ainda carrega.</summary>
    [Prova(50, "pantano")]
    private static void ProvarPantano(Mundo mundo)
    {
        if (mundo.Pantanos == 0) { Console.WriteLine("pântano: mundo sem brejo, pulei"); return; }
        if (!mundo.Brejeiros.Any(b => b.Tipo == BichoDoBrejo.Sapo) || !mundo.Brejeiros.Any(b => b.Tipo == BichoDoBrejo.Jacare)) throw new Exception("pântano: faltam sapos ou jacarés");
        var alvo = mundo.Brejeiros.First(b => b.Tipo == BichoDoBrejo.Jacare); // o jacaré aguenta mais de uma rodada: a mordida é certa
        var vitima = mundo.Habitantes.First(h => !h.Crianca && h.Vida > 0);
        var (andarAntes, posAntes, vidaAntes, nivelAntes, tesouroAntes) = (vitima.Andar, vitima.Posicao, vitima.Vida, vitima.Nivel, mundo.Tesouro);
        vitima.Expedicao = false; vitima.Voltando = false;
        alvo.Vida = 200; // dura várias rodadas: a mordida é certa
        var armaAntes = vitima.Arma; vitima.Arma = 0; // sem arma boa o jacaré não morre na primeira rodada, e a mordida é certa
        vitima.Andar = 0; vitima.Posicao = alvo.Posicao; vitima.Nivel = 20; vitima.Vida = 100000;
        var abatidosAntes = mundo.BrejeirosAbatidos;
        for (var i = 0; i < 200 && mundo.Brejeiros.Contains(alvo); i++) { vitima.Posicao = alvo.Posicao; mundo.Avancar(); } // a vítima passeia: segura ela junto do bicho
        if (mundo.BrejeirosAbatidos == abatidosAntes) throw new Exception($"pântano: ninguém abateu o bicho (vítima: {vitima.Acao}, expedição {vitima.Expedicao}, em {vitima.Posicao} / bicho em {alvo.Posicao})");
        // (quem matou o bicho é quem fica com Voltando: se foi outro morador por perto, a vítima pode não ter sido mordida)
        if (vitima.Voltando && vitima.Vida >= 100000) throw new Exception($"pântano: o bicho não mordeu (vida {vitima.Vida}/{vitima.VidaMaxima}, nível {vitima.Nivel}, abatidos +{mundo.BrejeirosAbatidos - abatidosAntes}, andar {vitima.Andar}, perto do bicho {mundo.Habitantes.Count(h => h.Andar == 0 && Math.Abs(h.Posicao.X - alvo.Posicao.X) + Math.Abs(h.Posicao.Y - alvo.Posicao.Y) <= 1)})");
        vitima.Andar = andarAntes; vitima.Posicao = posAntes; vitima.Nivel = nivelAntes; vitima.Arma = armaAntes; vitima.Vida = Math.Min(vidaAntes, vitima.VidaMaxima);
        Console.WriteLine($"pântano ok · sapos {mundo.Brejeiros.Count(b => b.Tipo == BichoDoBrejo.Sapo)} jacarés {mundo.Brejeiros.Count(b => b.Tipo == BichoDoBrejo.Jacare)} · abatidos {mundo.BrejeirosAbatidos}");

        var antigo = System.Text.Json.Nodes.JsonNode.Parse(mundo.Salvar())!.AsObject();
        antigo.Remove("Brejeiros");
        var velho = Mundo.Carregar(System.Text.Encoding.UTF8.GetBytes(antigo.ToJsonString()), 3);
        velho.Avancar();
        if (velho.Brejeiros.Count == 0) throw new Exception("pântano: save antigo não ganhou bichos");
    }
}
