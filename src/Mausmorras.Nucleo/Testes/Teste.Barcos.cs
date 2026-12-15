using System.Diagnostics;
using Mausmorras.Nucleo.Mapa;
using Mausmorras.Nucleo.Simulacao;

using Mausmorras.Nucleo.Rede;
namespace Mausmorras.Nucleo.Testes;

static partial class Teste
{
    /// <summary>Píer e barco: constrói numa margem, e pescadores passam a pescar de barco.</summary>
    [Prova(30, "barcos")]
    private static void ProvarBarcos(Mundo mundo)
    {
        var antes = mundo.Pieres;
        if (antes < 4)
        {
            if (mundo.MargemParaPier() is not { } margem) throw new Exception("barcos: nenhuma margem serve pra um píer");
            mundo.InvocarPoder("madeira");
            mundo.ConstruirEm("pier", margem);
            if (mundo.Pieres != antes + 1) throw new Exception("barcos: o píer não foi construído");
        }
        var cais = mundo.Andares[0].Mapa;
        if (!Enumerable.Range(0, cais.Largura).Any(x => Enumerable.Range(0, cais.Altura).Any(y => cais[x, y] == TipoDeCelula.Barco))) throw new Exception("barcos: não há barco no mapa");

        var elegiveis = mundo.Habitantes.Where(x => !x.Crianca && x.Andar == 0 && !x.Expedicao && x.Id % 100 < 34).Take(8).Select(x => x.Id).ToList();
        mundo.MudarOficioDoGrupo(elegiveis, Oficio.Pescador);
        var pescou = false;
        for (var i = 0; i < 3000 && !pescou; i++)
        {
            mundo.Avancar();
            pescou = mundo.Habitantes.Any(x => elegiveis.Contains(x.Id) && x.Acao == "pescando de barco");
        }
        if (!pescou)
        {
            var quadro = string.Join(" | ", mundo.Habitantes.Where(x => elegiveis.Contains(x.Id)).Select(x => $"{x.Acao} em {x.Posicao} andar {x.Andar} oficio {x.Oficio} voltando {x.Voltando} treino {x.Treino} pier {mundo.Andares[0].Distancia(Alvo.Pier, x.Posicao)} peixe {mundo.Andares[0].Distancia(Alvo.Peixe, x.Posicao)}"));
            throw new Exception($"barcos: ninguém chegou a pescar de barco (píeres {mundo.Pieres}, eleitos {elegiveis.Count}, comida {mundo.Comida}, dia {mundo.Dia}): {quadro}");
        }
        Console.WriteLine($"barcos ok · {mundo.Pieres} píeres");
    }
}
