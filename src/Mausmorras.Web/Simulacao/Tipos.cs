namespace Mausmorras.Web.Simulacao;

public enum Oficio { Explorador, Lenhador, Coletor, Guerreira, Pescador, Minerador, Bardo, Escritor }

/// <summary>Do mais fraco ao mais forte dentro de cada grupo; a ordem é usada pela tela e pela experiência.</summary>
public enum Especie { Rato, Goblin, Orc, Troll, Dragao, Lobo, Ogro, Gigante, Wyvern, Morcego, LoboGelado, Yeti, Colosso, Diabrete, Salamandra, Golem, Tita, Mago, Zumbi, Escorpiao, AranhaGigante, Esporo, UrsoPolar, Devorador, Unicornio, Gosma, ReiGoblin }

public enum Estacao { Primavera, Verao, Outono, Inverno }

/// <summary>O que cada campo de distância do <see cref="Andar"/> procura.</summary>
public enum Alvo { Subir, Descer, Fronteira, Ouro, Comida, Madeira, Peixe, Monstro, Chefe, Covil, Acampamento, Arena, Minerio, Pier, Gelo, Lava, Tesouro }
