using System.Text.Json.Serialization;
using Mausmorras.Nucleo.Mapa;

namespace Mausmorras.Nucleo.Simulacao;

public sealed class Habitante
{
    public required int Id { get; init; }
    public required string Nome { get; init; }
    public required string Sobrenome { get; init; }
    public required bool Feminino { get; init; }
    public required Oficio Oficio { get; set; }
    public long NascidoEm { get; set; }
    public bool Crianca { get; set; }

    public Posicao Posicao { get; set; }
    public int Andar { get; set; }
    public Posicao Rumo { get; set; }
    public string Acao { get; set; } = "acordando";

    public int Nivel { get; set; } = 1;
    public int Experiencia { get; set; }
    public int Vida { get; set; } = 30;
    public int VidaMaxima => Crianca ? 15 : 25 + Nivel * 6 + (Oficio == Oficio.Guerreira ? 20 : 0);
    /// <summary>Chefes derrubados, e o título que isso rendeu.</summary>
    public int Chefes { get; set; }
    public string? Titulo { get; set; }
    public int Arma { get; set; }
    public int Armadura { get; set; }
    public double Fome { get; set; }

    public int Carga { get; set; }
    /// <summary>Carne de caça que o caçador carrega até a praça (vira comida).</summary>
    public int Carne { get; set; }
    public bool Voltando { get; set; }
    /// <summary>Passos que faltam numa caminhada solta, antes de voltar ao trabalho.</summary>
    public int Folga { get; set; }
    /// <summary>Ciclos que faltam de treino na arena.</summary>
    public int Treino { get; set; }
    public bool Expedicao { get; set; }
    /// <summary>Em que andar está o chefe que a expedição caça.</summary>
    public int AndarDaExpedicao { get; set; }
    /// <summary>Caminho que o jogador mandou seguir; enquanto houver passos, ele vale mais que a rotina.</summary>
    [JsonIgnore] // uma ordem em andamento não vale a pena guardar no save
    public Queue<Posicao> Ordem { get; } = new();

    /// <summary>Quem teve o ofício escolhido pelo jogador não é remanejado pela vila (até o servidor reiniciar).</summary>
    [JsonIgnore]
    public bool EscolhidoPeloJogador { get; set; }

    /// <summary>Até quando a fúria de batalha, comprada pelo jogador, dura.</summary>
    [JsonIgnore]
    public long FuriaAte { get; set; }

    /// <summary>Até que ciclo a investida está descansando.</summary>
    [JsonIgnore]
    public long Recarga { get; set; }

    /// <summary>O que feriu por último; vira o epitáfio na crônica.</summary>
    [JsonIgnore]
    public string? Ferimento { get; set; }

    /// <summary>Saiu em excursão às ruínas de um bioma distante: leva ração (a fome não passa de um teto) até voltar à praça.</summary>
    [JsonIgnore]
    public bool NaExcursao { get; set; }

    /// <summary>Dia da última conversa com o jogador; uma por dia.</summary>
    [JsonIgnore]
    public long UltimaConversa { get; set; }

    /// <summary>Parentes (ids de outros habitantes; 0 = ninguém). Um id que não está mais vivo é parente falecido.</summary>
    public int MaeId { get; set; }
    public int PaiId { get; set; }
    public int ConjugeId { get; set; }
    public int RivalId { get; set; }

    /// <summary>Humor de 0 a 100 (50 neutro). Vai no save pelo módulo "moral" (Mundo.Moral.cs), não por aqui.</summary>
    [JsonIgnore]
    public int Humor { get; set; } = 50;

    /// <summary>Até que dia dura o luto por um parente.</summary>
    [JsonIgnore]
    public long LutoAteDia { get; set; }

    /// <summary>Ouviu um bardo hoje; contagem do que fez hoje (trabalho e descanso) para o humor. Só da memória.</summary>
    [JsonIgnore]
    public bool OuviuBardo { get; set; }
    [JsonIgnore]
    public int Trabalhou { get; set; }
    [JsonIgnore]
    public int Descansou { get; set; }
    [JsonIgnore]
    public int Amostras { get; set; }

    public string NomeCompleto => $"{Nome} {Sobrenome}";
}
