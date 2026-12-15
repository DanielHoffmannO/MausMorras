namespace Mausmorras.Jogo.Simulacao;

public enum Oficio { Explorador, Lenhador, Coletor, Guerreira, Pescador, Minerador, Bardo, Escritor }

/// <summary>
/// A espécie de um monstro. O NÚMERO é o que vai no save e na rede (e é a chave em wwwroot/js/dados/*.js): nunca renumere.
/// Faixas: 0-31 são as espécies antigas (fechada); cada módulo novo recebe um bloco de 8 a partir de 32 (ver ARQUITETURA.md)
/// e declara o seu aqui mesmo, no fim do enum, com o número explícito dentro do bloco. Duplicado é pego pela prova "enums".
/// </summary>
public enum Especie
{
    Rato = 0,
    Goblin = 1,
    Orc = 2,
    Troll = 3,
    Dragao = 4,
    Lobo = 5,
    Ogro = 6,
    Gigante = 7,
    Wyvern = 8,
    Morcego = 9,
    LoboGelado = 10,
    Yeti = 11,
    Colosso = 12,
    Diabrete = 13,
    Salamandra = 14,
    Golem = 15,
    Tita = 16,
    Mago = 17,
    Zumbi = 18,
    Escorpiao = 19,
    AranhaGigante = 20,
    Esporo = 21,
    UrsoPolar = 22,
    Devorador = 23,
    Unicornio = 24,
    Gosma = 25,
    ReiGoblin = 26,
}

public enum Estacao { Primavera, Verao, Outono, Inverno }

/// <summary>O que cada campo de distância do <see cref="Andar"/> procura.</summary>
public enum Alvo
{
    Subir = 0,
    Descer = 1,
    Fronteira = 2,
    Ouro = 3,
    Comida = 4,
    Madeira = 5,
    Peixe = 6,
    Monstro = 7,
    Chefe = 8,
    Covil = 9,
    Acampamento = 10,
    Arena = 11,
    Minerio = 12,
    Pier = 13,
    Gelo = 14,
    Lava = 15,
    Tesouro = 16,
    // módulos novos: números a partir de 32, em bloco combinado (ver ARQUITETURA.md)
}
