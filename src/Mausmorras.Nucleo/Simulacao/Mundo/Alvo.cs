namespace Mausmorras.Nucleo.Simulacao;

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
    // módulos novos: números a partir de 32, em bloco combinado (ver docs/ARQUITETURA.md)
}
