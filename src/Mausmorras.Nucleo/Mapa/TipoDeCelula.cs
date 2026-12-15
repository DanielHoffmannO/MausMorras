namespace Mausmorras.Nucleo.Mapa;

/// <summary>
/// O tipo de uma célula do mapa. O NÚMERO vai no save (um byte por célula) e na rede, e é a chave em wwwroot/js/dados/*.js: nunca renumere.
/// Faixas: 0-79 são as células antigas (fechada); cada módulo novo recebe um bloco de 8 a partir de 80 (ver docs/ARQUITETURA.md)
/// e declara as suas aqui no fim, com o número explícito dentro do bloco. 255 = não explorada (nunca use). Duplicado é pego pela prova "enums".
/// </summary>
public enum TipoDeCelula
{
    Parede = 0,
    ParedeDecorada = 1,
    Chao = 2,
    Porta = 3,
    Escada = 4,
    Grama = 5,
    Agua = 6,
    Entulho = 7,
    Ouro = 8,
    Item = 9,
    Terra = 10,
    Pedra = 11,
    Casa = 12,
    Arvore = 13,
    EntradaMasmorra = 14,
    SaidaParaVila = 15,
    PisoDaCasa = 16,
    Fogueira = 17,
    ArvoreFrutifera = 18,
    Cama = 19,
    Bau = 20,
    Plantacao = 21,

    // usadas pela versão web
    Muralha = 22,
    Torre = 23,
    Enfermaria = 24,
    Ferraria = 25,
    Taverna = 26,
    Templo = 27,
    Tumulo = 28,
    Cogumelo = 29,
    Cristal = 30,
    Armadilha = 31,
    Altar = 32,
    Acampamento = 33,
    Tocha = 34,
    Ossos = 35,
    Arena = 36,
    Mercado = 37,
    Areia = 38,
    Estrada = 39,
    Ponte = 40,
    Flor = 41,
    Biblioteca = 42,
    Estatua = 43,
    Castelo = 44,
    CasaDePedra = 45,
    Mina = 46,
    Brejo = 47,
    Junco = 48,
    Mangue = 49,
    Pier = 50,
    Barco = 51,
    Gelo = 52,
    Neve = 53,
    Geleira = 54,
    Lava = 55,
    Basalto = 56,
    Cinzas = 57,
    Fogo = 58,
    Queimado = 59,

    // biomas da superfície (deserto e selva)
    Duna = 60,
    Cacto = 61,
    Oasis = 62,
    MataDensa = 63,
    Cipo = 64,
    Lama = 65,

    // campo de cogumelos e tundra
    Micelio = 66,
    CogumeloGigante = 67,
    Tundra = 68,
    Pinheiro = 69,

    // terras corrompidas e terras sagradas
    TerraCorrompida = 70,
    ArvoreRetorcida = 71,
    Espinhos = 72,
    ChaoSagrado = 73,
    CristalSagrado = 74,
    FlorBrilhante = 75,

    // jazida visível (veios em volta da mina)
    Veio = 80
}
